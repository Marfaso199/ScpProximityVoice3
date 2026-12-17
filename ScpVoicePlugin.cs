using System;
using Exiled.API.Features;

namespace ScpProximityVoice
{
    public sealed class ScpVoicePlugin : Plugin<Config>
    {
        private VoiceRelay relay;
        private ProximityKey proximityKey;

        public override string Name => "ScpProximityVoice";
        public override string Author => "TuNombre";
        public override string Prefix => "scp_proximity_voice";
        public override Version Version { get; } = new Version(1, 2, 0);
        public override Version RequiredExiledVersion { get; } = new Version(9, 15, 3);

        public override void OnEnabled()
        {
            proximityKey = new ProximityKey(this);
            proximityKey.Register();

            relay = new VoiceRelay(this, proximityKey);
            relay.Register();
            base.OnEnabled();
        }

        public override void OnDisabled()
        {
            relay?.Unregister();
            relay = null;

            proximityKey?.Unregister();
            proximityKey = null;
            base.OnDisabled();
        }
    }
}
