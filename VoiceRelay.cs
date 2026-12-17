using System;
using System.Collections.Generic;
using Exiled.API.Features;
using Exiled.API.Features.Roles;
using Exiled.API.Features.Toys;
using Exiled.Events.EventArgs.Player;
using UnityEngine;
using VoiceChat;
using VoiceChat.Networking;
using PlayerEvents = Exiled.Events.Handlers.Player;

namespace ScpProximityVoice
{
    internal sealed class VoiceRelay
    {
        private const float MaxVolumePercent = 3000f;

        private readonly ScpVoicePlugin plugin;
        private readonly ProximityKey proximityKey;
        private readonly Dictionary<Player, Session> sessions = new Dictionary<Player, Session>();

        public VoiceRelay(ScpVoicePlugin plugin, ProximityKey proximityKey)
        {
            this.plugin = plugin;
            this.proximityKey = proximityKey;
        }

        private Config Config => plugin.Config;

        public void Register()
        {
            PlayerEvents.VoiceChatting += OnVoiceChatting;
            PlayerEvents.ReceivingVoiceMessage += OnReceivingVoiceMessage;
            PlayerEvents.ChangingRole += OnChangingRole;
            PlayerEvents.Destroying += OnDestroying;
        }

        public void Unregister()
        {
            PlayerEvents.VoiceChatting -= OnVoiceChatting;
            PlayerEvents.ReceivingVoiceMessage -= OnReceivingVoiceMessage;
            PlayerEvents.ChangingRole -= OnChangingRole;
            PlayerEvents.Destroying -= OnDestroying;

            foreach (Session session in sessions.Values)
                DestroySpeaker(session);

            sessions.Clear();
        }

        // SCP -> humano: reenvía el paquete por un SpeakerToy.
        //
        // Q (canal SCP) sin la tecla de proximidad: no se toca, solo lo oyen
        // los SCP como en el juego base.
        // Con la tecla de proximidad (Hold/Toggle): se cancela el envío al
        // canal SCP (IsAllowed = false, así ningún SCP lo recibe) y el mismo
        // paquete se manda amplificado a los humanos cercanos. Cada paquete
        // va por un solo camino, así que no hay audio duplicado.
        private void OnVoiceChatting(VoiceChattingEventArgs ev)
        {
            if (!Config.ScpToHuman || !ev.IsAllowed || ev.Player == null)
                return;

            // Si el SCP ya habla por Proximity (p. ej. los altavoces de 079),
            // los humanos lo oyen de forma nativa y reenviarlo lo duplicaría.
            if (ev.Player.VoiceChannel != VoiceChatChannel.ScpChat)
                return;

            if (!ev.Player.IsAlive || ev.Player.IsMuted)
                return;

            if (!proximityKey.IsActive(ev.Player))
                return;

            // Modo exclusivo: los demás SCP no reciben esta voz.
            if (Config.ProximityActivation != ProximityActivation.Always)
                ev.IsAllowed = false;

            VoiceMessage message = ev.VoiceMessage;
            if (message.Data == null || message.DataLength <= 0)
                return;

            if (!sessions.TryGetValue(ev.Player, out Session session))
            {
                session = new Session();
                sessions.Add(ev.Player, session);
            }

            if (Time.time >= session.NextRefresh)
                Refresh(ev.Player, session);

            if (session.Listeners.Count == 0 || !HasSpeaker(session))
                return;

            SendAmplified(ev.Player, session, message);
        }

        // Amplifica el paquete y lo envía. Si algo falla, manda el original
        // para que la comunicación nunca se corte.
        private void SendAmplified(Player scp, Session session, VoiceMessage message)
        {
            float gain = Mathf.Clamp(Config.VolumePercent, 0f, MaxVolumePercent) / 100f;

            if (gain <= 0f)
                return;

            if (Mathf.Approximately(gain, 1f) && !Config.Limiter)
            {
                session.Speaker.Play(message.Data, message.DataLength, session.Listeners);
                return;
            }

            if (!session.AmplifierFailed)
            {
                try
                {
                    if (session.Amplifier == null)
                        session.Amplifier = new VoiceAmplifier();

                    if (session.Amplifier.TryProcess(message.Data, message.DataLength, gain, Config.Limiter, out byte[] data, out int length))
                    {
                        session.Speaker.Play(data, length, session.Listeners);
                        return;
                    }
                }
                catch (Exception e)
                {
                    // Desactiva la amplificación para este SCP y sigue sin ella.
                    Log.Error($"No se pudo amplificar la voz de {scp.Nickname}, se envía sin amplificar: {e}");
                    session.AmplifierFailed = true;
                    DisposeAmplifier(session);
                }
            }

            session.Speaker.Play(message.Data, message.DataLength, session.Listeners);
        }

        // Humano -> SCP: conserva la voz nativa y solo aplica el radio.
        private void OnReceivingVoiceMessage(ReceivingVoiceMessageEventArgs ev)
        {
            if (!ev.IsAllowed || ev.Player == null || ev.Sender == null)
                return;

            // Los NPC se ignoran para no afectar a bots de audio de otros plugins.
            if (!ev.Sender.IsHuman || ev.Sender.IsNPC)
                return;

            if (ev.Player.IsHuman || !ev.Player.IsAlive)
                return;

            // El intercom y los demás canales no se tocan.
            VoiceChatChannel channel = ev.VoiceMessage.Channel;
            if (channel != VoiceChatChannel.Proximity && channel != VoiceChatChannel.Radio)
                return;

            if (!Config.HumanToScp || !InRange(GetVoicePosition(ev.Player), GetVoicePosition(ev.Sender)))
                ev.IsAllowed = false;
        }

        private void OnChangingRole(ChangingRoleEventArgs ev)
        {
            if (!ev.IsAllowed || ev.Player == null)
                return;

            Forget(ev.Player);
            proximityKey.Forget(ev.Player);
        }

        private void OnDestroying(DestroyingEventArgs ev)
        {
            if (ev.Player == null)
                return;

            Forget(ev.Player);
            proximityKey.Forget(ev.Player);
        }

        private void Refresh(Player scp, Session session)
        {
            session.NextRefresh = Time.time + Mathf.Max(0f, Config.UpdateInterval);
            session.Listeners.Clear();

            Vector3 origin = GetVoicePosition(scp);

            foreach (Player player in Player.List)
            {
                if (player == scp || !player.IsConnected || player.IsNPC || !player.IsHuman)
                    continue;

                if (player.Connection != null && InRange(origin, player.Position))
                    session.Listeners.Add(player);
            }

            if (session.Listeners.Count == 0)
                return;

            if (HasSpeaker(session))
            {
                session.Speaker.Position = origin;
                ApplySpeakerSettings(session.Speaker);
            }
            else
            {
                CreateSpeaker(scp, session, origin);
            }
        }

        private void CreateSpeaker(Player scp, Session session, Vector3 position)
        {
            if (!TryGetFreeControllerId(out byte controllerId))
            {
                Log.Debug("No hay ControllerId libres para crear el altavoz.");
                return;
            }

            Speaker speaker = Speaker.Create(position, null, null, false);
            speaker.ControllerId = controllerId;
            ApplySpeakerSettings(speaker);
            speaker.Spawn();

            // Altavoz nuevo = flujo de audio nuevo para el cliente, así que el
            // codificador también empieza de cero.
            DisposeAmplifier(session);
            session.Speaker = speaker;
            Log.Debug($"Altavoz {controllerId} creado para {scp.Nickname} ({scp.Role.Type}).");
        }

        // También se aplica en cada recálculo, así un "reload configs" tiene
        // efecto sin reiniciar la ronda. Mirror solo envía lo que cambia.
        private void ApplySpeakerSettings(Speaker speaker)
        {
            float maxDistance = Mathf.Max(0f, Config.MaxDistance);

            speaker.IsSpatial = Config.DistanceFalloff;
            speaker.MinDistance = Mathf.Clamp(Config.MinDistance, 0f, maxDistance);
            speaker.MaxDistance = maxDistance;

            // Volumen máximo del AudioSource del cliente; la amplificación real
            // se hace sobre la señal en VoiceAmplifier.
            speaker.Volume = 1f;
        }

        // Se ejecuta solo al crear un altavoz, no en cada paquete.
        private static bool TryGetFreeControllerId(out byte controllerId)
        {
            HashSet<byte> used = new HashSet<byte>();
            foreach (AdminToys.SpeakerToy toy in UnityEngine.Object.FindObjectsOfType<AdminToys.SpeakerToy>())
                used.Add(toy.NetworkControllerId);

            for (int id = byte.MaxValue; id > 0; id--)
            {
                if (used.Contains((byte)id))
                    continue;

                controllerId = (byte)id;
                return true;
            }

            controllerId = 0;
            return false;
        }

        // Borra al jugador como emisor y como oyente.
        private void Forget(Player player)
        {
            if (sessions.TryGetValue(player, out Session own))
            {
                DestroySpeaker(own);
                sessions.Remove(player);
            }

            foreach (Session session in sessions.Values)
                session.Listeners.Remove(player);
        }

        private bool InRange(Vector3 a, Vector3 b)
        {
            float max = Mathf.Max(0f, Config.MaxDistance);
            return (a - b).sqrMagnitude <= max * max;
        }

        private static Vector3 GetVoicePosition(Player player) =>
            player.Role is Scp079Role scp079 ? scp079.CameraPosition : player.Position;

        private static bool HasSpeaker(Session session) =>
            session.Speaker != null && session.Speaker.Base != null;

        private static void DestroySpeaker(Session session)
        {
            if (HasSpeaker(session))
                session.Speaker.Destroy();

            session.Speaker = null;
            DisposeAmplifier(session);
        }

        private static void DisposeAmplifier(Session session)
        {
            session.Amplifier?.Dispose();
            session.Amplifier = null;
        }

        private sealed class Session
        {
            public List<Player> Listeners { get; } = new List<Player>();
            public Speaker Speaker { get; set; }
            public float NextRefresh { get; set; }
            public VoiceAmplifier Amplifier { get; set; }
            public bool AmplifierFailed { get; set; }
        }
    }
}
