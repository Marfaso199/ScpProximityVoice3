# ScpProximityVoice

Plugin de EXILED 9.15.3 para SCP: Secret Laboratory que permite a los SCP hablar con los humanos cercanos, con la voz amplificada.

- **Q (Voice Chat):** canal SCP normal del juego. Solo lo oyen los demás SCP.
- **Tecla de proximidad (V por defecto):** la voz del SCP va **solo** a los humanos que están dentro de `max_distance`, amplificada. Los demás SCP no la oyen.

## Cómo funciona la tecla

El servidor no recibe las teclas del juego, solo paquetes de voz con un canal. Para un SCP, la voz siempre llega por el canal `ScpChat`, así que con eso solo no se puede distinguir Q de V.

Por eso la tecla de proximidad es un **ajuste específico del servidor**:

- Aparece en **Ajustes → Server-specific → SCP Proximity Chat**.
- Cada jugador puede cambiarla ahí, y el juego la guarda por servidor.
- Cuando el jugador la aprieta o la suelta, el cliente le avisa al servidor.

Mientras la tecla está activa, cada paquete que el SCP manda por el canal SCP:

1. Se cancela (`VoiceChatting.IsAllowed = false`), así que ningún SCP lo recibe.
2. Se amplifica y se envía a los humanos cercanos mediante un altavoz (SpeakerToy).

Cada paquete va por un solo camino, así que no hay audio duplicado. No se usa Harmony ni reflexión: todo funciona con eventos y APIs públicas de EXILED.

### Importante sobre V

La voz solo llega al servidor si el cliente la transmite. Si al apretar solo V un SCP no transmite voz (no aparece el indicador del micrófono), hay dos opciones:

- **Mantener V + Q juntas.** Q transmite la voz y V la desvía a los humanos.
- **Usar `proximity_activation: Toggle`.** Apretás V una vez para activar el modo, hablás con Q y volvés a apretar V para desactivarlo.

## Configuración (`config.yml`, sección `scp_proximity_voice`)

```yaml
scp_proximity_voice:
  is_enabled: true
  debug: false
  max_distance: 12          # radio de comunicación en metros (ambas direcciones)
  update_interval: 0.1      # segundos entre recálculos de oyentes
  scp_to_human: true        # SCP -> humanos
  human_to_scp: true        # humanos -> SCP
  volume_percent: 400       # VOLUMEN: 100 = original, 400 = x4 (0 a 3000)
  limiter: true             # anti-saturación
  distance_falloff: true    # false = mismo volumen en todo el radio
  min_distance: 5           # volumen completo hasta esta distancia
  proximity_activation: Hold   # Hold | Toggle | Always
  proximity_key: V             # tecla sugerida (cada jugador puede cambiarla)
  keybind_setting_id: 51730    # ID único del ajuste (el encabezado usa +1)
  keybind_header: SCP Proximity Chat
  keybind_label: Hablar con humanos cercanos (SCP)
  keybind_hint: ...
  toggle_on_hint: ...
  toggle_off_hint: ...
```

- `Hold`: proximidad mientras se mantiene la tecla.
- `Toggle`: la tecla activa o desactiva el modo y muestra un aviso en pantalla.
- `Always`: comportamiento de la versión anterior. Todo lo que el SCP dice por el canal SCP también lo oyen los humanos cercanos, y no se registra ninguna tecla.

Los cambios de `proximity_activation`, `proximity_key`, `keybind_*` necesitan reiniciar el servidor. El resto se aplica con `reload configs`.

## Compilar

**Opción A: GitHub Actions.** Subí el proyecto a tu repositorio. El workflow `.github/workflows/build.yml` descarga las referencias de SCP:SL y genera `ScpProximityVoice.dll` como artefacto.

**Opción B: local.**

1. Instalá el [.NET SDK](https://dotnet.microsoft.com/download) 8 o posterior.
2. Descargá las referencias desde https://exmod-team.github.io/SL-References/Dev.zip y descomprimilas.
3. Ejecutá:

   ```powershell
   $env:EXILED_REFERENCES = "C:\ruta\a\References"
   dotnet build ScpProximityVoice.csproj -c Release
   ```

   El archivo queda en `bin/Release/ScpProximityVoice.dll`.

## Instalar

1. Copiá `ScpProximityVoice.dll` a `EXILED/Plugins/` en el servidor.
2. Reiniciá el servidor. La config se genera sola.
3. Dependencias: solo EXILED 9.15.3. No hace falta ningún otro DLL.

## Pruebas recomendadas en el servidor

1. Un SCP habla con Q: los SCP lo oyen y los humanos no.
2. Un SCP habla con la tecla de proximidad: los humanos cercanos lo oyen.
3. Mismo caso que el 2: los otros SCP no lo oyen.
4. El SCP alterna entre Q y la tecla de proximidad sin cortes.
5. Dos SCP hablan por Q mientras otro usa proximidad.
6. Los humanos siguen hablando por proximidad y por radio con normalidad.
7. El volumen amplificado se nota en proximidad (probá `volume_percent` entre 300 y 800).
8. No hay voces duplicadas.
