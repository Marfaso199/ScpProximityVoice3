using System.ComponentModel;
using Exiled.API.Interfaces;

namespace ScpProximityVoice
{
    public sealed class Config : IConfig
    {
        [Description("Activa o desactiva el plugin.")]
        public bool IsEnabled { get; set; } = true;

        [Description("Muestra mensajes de depuración en la consola.")]
        public bool Debug { get; set; } = false;

        [Description("Distancia máxima de comunicación, en metros, en ambas direcciones.")]
        public float MaxDistance { get; set; } = 12f;

        [Description("Segundos entre recálculos de oyentes mientras un SCP habla. 0 = en cada paquete.")]
        public float UpdateInterval { get; set; } = 0.1f;

        [Description("Permite que los SCP hablen con los humanos.")]
        public bool ScpToHuman { get; set; } = true;

        [Description("Permite que los humanos hablen con los SCP.")]
        public bool HumanToScp { get; set; } = true;

        [Description("Volumen de la voz de los SCP en porcentaje. 100 = volumen original, 400 = cuatro veces más fuerte. Amplifica la señal de audio real (0 a 3000).")]
        public float VolumePercent { get; set; } = 400f;

        [Description("Limitador anti-saturación. Evita que la voz amplificada distorsione. Se recomienda dejarlo activado.")]
        public bool Limiter { get; set; } = true;

        [Description("true = la voz baja con la distancia (sonido 3D). false = se escucha al mismo volumen en todo el radio de MaxDistance.")]
        public bool DistanceFalloff { get; set; } = true;

        [Description("Distancia, en metros, hasta la que el SCP se escucha a volumen completo. Solo se usa si DistanceFalloff es true.")]
        public float MinDistance { get; set; } = 5f;

        [Description("Cómo se activa el Proximity Chat de los SCP. Hold = mientras se mantiene la tecla de proximidad. Toggle = la tecla activa/desactiva el modo. Always = comportamiento anterior: todo lo que el SCP dice por el canal SCP también lo oyen los humanos cercanos. En Hold y Toggle la voz va SOLO a los humanos y los demás SCP no la oyen.")]
        public ProximityActivation ProximityActivation { get; set; } = ProximityActivation.Hold;

        [Description("Tecla sugerida para el Proximity Chat. Cada jugador puede cambiarla en Ajustes > Server-specific. Requiere reiniciar el servidor para aplicarse.")]
        public UnityEngine.KeyCode ProximityKey { get; set; } = UnityEngine.KeyCode.V;

        [Description("ID del ajuste de tecla (debe ser único entre todos los plugins del servidor). El encabezado usa este ID + 1.")]
        public int KeybindSettingId { get; set; } = 51730;

        [Description("Título de la sección en Ajustes > Server-specific.")]
        public string KeybindHeader { get; set; } = "SCP Proximity Chat";

        [Description("Nombre de la tecla en Ajustes > Server-specific.")]
        public string KeybindLabel { get; set; } = "Hablar con humanos cercanos (SCP)";

        [Description("Descripción que aparece al pasar el mouse sobre la tecla.")]
        public string KeybindHint { get; set; } = "Como SCP, mantené esta tecla mientras hablás para que te escuchen los humanos cercanos en lugar de los demás SCP.";

        [Description("Mensaje al activar el modo proximidad (solo en modo Toggle). Vacío = sin mensaje.")]
        public string ToggleOnHint { get; set; } = "<color=green>Proximity Chat ACTIVADO</color>: los humanos cercanos te escuchan.";

        [Description("Mensaje al desactivar el modo proximidad (solo en modo Toggle). Vacío = sin mensaje.")]
        public string ToggleOffHint { get; set; } = "<color=red>Proximity Chat DESACTIVADO</color>: hablás por el canal SCP.";
    }

    public enum ProximityActivation
    {
        Hold,
        Toggle,
        Always,
    }
}
