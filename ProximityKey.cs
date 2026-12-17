using System.Collections.Generic;
using System.Linq;
using Exiled.API.Features;
using Exiled.API.Features.Core.UserSettings;
using UnityEngine;

namespace ScpProximityVoice
{
    /// <summary>
    /// Tecla de Proximity Chat como "ajuste específico del servidor" (SSS).
    ///
    /// El servidor no recibe las teclas del juego: solo le llegan paquetes de
    /// voz con un canal. Para los SCP la voz normal llega siempre como
    /// ScpChat, así que no hay forma de distinguir Q de V solo con la voz.
    /// Un KeybindSetting sí le avisa al servidor cuándo el jugador aprieta y
    /// suelta la tecla, y cada jugador puede cambiarla en
    /// Ajustes → Server-specific.
    /// </summary>
    internal sealed class ProximityKey
    {
        // Los últimos paquetes de voz pueden llegar un poco después de soltar
        // la tecla; durante este margen siguen yendo por proximidad para que
        // el final de la frase no se cuele en el canal SCP.
        private const float ReleaseGraceSeconds = 0.25f;

        private readonly ScpVoicePlugin plugin;
        private readonly Dictionary<Player, KeyState> states = new Dictionary<Player, KeyState>();
        private List<SettingBase> registered;

        public ProximityKey(ScpVoicePlugin plugin) => this.plugin = plugin;

        private Config Config => plugin.Config;

        public void Register()
        {
            if (Config.ProximityActivation == ProximityActivation.Always)
                return;

            HeaderSetting header = new HeaderSetting(Config.KeybindSettingId + 1, Config.KeybindHeader);

            KeybindSetting keybind = new KeybindSetting(
                Config.KeybindSettingId,
                Config.KeybindLabel,
                Config.ProximityKey,
                preventInteractionOnGUI: true,
                allowSpectatorTrigger: false,
                hintDescription: Config.KeybindHint,
                collectionId: byte.MaxValue,
                header: header,
                onChanged: OnKeyChanged);

            registered = SettingBase.Register(new SettingBase[] { keybind }).ToList();
        }

        public void Unregister()
        {
            if (registered != null)
                SettingBase.Unregister(settings: registered);

            registered = null;
            states.Clear();
        }

        /// <summary>
        /// Indica si la voz ScpChat de este SCP debe ir por proximidad (a los
        /// humanos) en lugar de por el canal SCP.
        /// </summary>
        public bool IsActive(Player player)
        {
            switch (Config.ProximityActivation)
            {
                case ProximityActivation.Always:
                    return true;

                case ProximityActivation.Toggle:
                    return states.TryGetValue(player, out KeyState toggle) && toggle.Toggled;

                default:
                    if (SettingBase.TryGetSetting(player, Config.KeybindSettingId, out KeybindSetting keybind) && keybind.IsPressed)
                        return true;

                    return states.TryGetValue(player, out KeyState hold)
                        && (hold.Pressed || Time.time - hold.ReleasedAt <= ReleaseGraceSeconds);
            }
        }

        public void Forget(Player player) => states.Remove(player);

        private void OnKeyChanged(Player player, SettingBase setting)
        {
            if (player == null || !(setting is KeybindSetting keybind))
                return;

            if (!states.TryGetValue(player, out KeyState state))
            {
                state = new KeyState { ReleasedAt = float.MinValue };
                states.Add(player, state);
            }

            bool pressed = keybind.IsPressed;
            if (pressed == state.Pressed)
                return;

            state.Pressed = pressed;

            if (!pressed)
            {
                state.ReleasedAt = Time.time;
                return;
            }

            if (Config.ProximityActivation != ProximityActivation.Toggle || !player.IsScp || !player.IsAlive)
                return;

            state.Toggled = !state.Toggled;

            string hint = state.Toggled ? Config.ToggleOnHint : Config.ToggleOffHint;
            if (!string.IsNullOrEmpty(hint))
                player.ShowHint(hint, 3f);
        }

        private sealed class KeyState
        {
            public bool Pressed { get; set; }
            public float ReleasedAt { get; set; }
            public bool Toggled { get; set; }
        }
    }
}
