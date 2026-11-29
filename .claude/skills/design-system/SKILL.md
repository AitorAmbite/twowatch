---
name: design-system
description: Sistema de diseño "Mimitos" (coquette, tonos pastel) para twowatch, una web para ver vídeos de YouTube en pareja. Úsala al crear o revisar cualquier UI (componentes Blazor/CSS, pantallas, estilos) para respetar tokens, componentes y reglas de uso.
---

# Mimitos · sistema de diseño coquette

Web para ver vídeos de YouTube juntos. Tono: cálido, tierno, pastel. Copy en español, cercano ("juntitos", "notitas").

## Fuentes
- Tokens y clases base: [tokens.css](tokens.css). Cópialo tal cual a la app (p. ej. `wwwroot/css/tokens.css`) y enlázalo una vez; **no dupliques valores**.
- Referencia de maquetación (formato `<x-dc>`, no renderiza en navegador): `references/Main.dc.html` (fundamentos), `references/Componentes.dc.html`, `references/Sala.dc.html` (pantalla de ejemplo). Léelos para copiar estructura, medidas y estilos de un componente concreto.

## Reglas obligatorias
1. Texto sobre fondo pastel **siempre ciruela** `--mm-ciruela`, nunca blanco. (Único blanco: sobre frambuesa.)
2. Frambuesa `--mm-frambuesa` es el acento fuerte: **máximo un botón `strong` por pantalla**.
3. Pinyon Script (`--mm-font-script`) solo adorno, **≤ 4 palabras**, nunca en botones.
4. Botones y chips: **píldora** (`--mm-radius-pill`). Tarjetas: esquinas 20–28px (`--mm-radius-md/lg`).
5. Borde discontinuo `--mm-stitch` (puntada) para enmarcar y separar; es también el estado deshabilitado.
6. Nada de colores, tamaños, radios o sombras hardcodeados: usa variables `--mm-*`.

## Tokens (resumen)
- Color: nata `#FFF8F6` (fondo), algodón `#FBE3EA` (superficies), rosa lazo `#F4B6C8` (primario/bordes), frambuesa `#B8436B` (acento/enlaces/iconos), ciruela `#5A2340` (texto), malva `#8A5A6E` (secundario), lavanda, menta (+ `-texto` `#1F4D37`, `-punto` `#2F7A55`), cielito, mantequilla.
- Tipografía: títulos y cuerpo `Nunito` (títulos peso 800, legible; ya no se usa Cormorant), adorno `Pinyon Script`. Escala: display 64, title 36, subtitle 20, body 16, label 12 (mayúsculas, `letter-spacing .12em`, peso 800), script 40.
- Espaciado: 4/8/12/16/24/32/48 (`--mm-space-1..7`).
- Sombras: `--mm-shadow-soft`, `--mm-shadow-float` (tinte frambuesa).

## Componentes
| Componente | Clase / patrón | Notas |
|---|---|---|
| Botón primario | `.mm-btn .mm-btn--primary` | rosa lazo, texto ciruela, 48px |
| Botón fuerte | `.mm-btn--strong` | frambuesa + blanco; 1 por pantalla |
| Secundario | `.mm-btn--secondary` | borde 2px rosa lazo |
| Ghost | `.mm-btn--ghost` | texto frambuesa subrayado |
| Deshabilitado | `:disabled` | borde puntada, malva |
| Icon button | 48–56px círculo, fondo algodón, `aria-label` obligatorio | corazón, destello, lazo |
| Chip | `.mm-chip` + `aria-pressed="true"` | seleccionado: borde frambuesa + fondo rosa lazo |
| Campo | `.mm-input` / contenedor píldora con icono y botón; `aria-invalid="true"` | error: borde frambuesa + mensaje 13px/700 frambuesa. Siempre `<label>` (visible u oculto) |
| Tarjeta de vídeo | `.mm-card` | miniatura 16:9, insignias (categoría arriba-izq, duración abajo-der en ciruela/blanco), título 17px/800, canal en malva, corazón favorito |
| Avatares | círculos 42–48px, borde 3px nata, solapados −10/−12px | colores cielito/algodón |
| Estado "en la sala" | píldora menta, punto `--mm-menta-punto`, label en mayúsculas | texto `--mm-menta-texto` |
| Interruptor | `role="switch"` + `aria-checked` | etiqueta + track/knob píldora |
| Progreso | barra 10px píldora, relleno rosa lazo, pulgar 18px frambuesa con borde 3px nata | tiempos 12–13px malva |
| Aviso/toast | `role="status"`, fondo nata, radio 20, sombra | icono lazo + texto 14px/700 |
| Notitas (chat) | burbujas radio 18 con esquina 6 hacia el emisor; ella: nata, tú: rosa lazo; panel lavanda | |
| Marco del reproductor | contenedor `padding 10px`, radio 32, borde puntada, fondo algodón; interior 16:9 ciruela radio 24 | botón play 84px rosa lazo |

Layout de sala: cabecera con borde puntada inferior, `max-width 1360`, padding 32, contenido en `flex-wrap` (reproductor `flex 999 1 640px` + aside `flex 1 1 340px`), gap 28. Paneles laterales: radio 28, padding 24, fondo blanco/lavanda.

Logo: lazo SVG (stroke frambuesa 1.8, viewBox 40×28) + "TwoWatch" en Nunito 800, 32px. Ver `references/Sala.dc.html`.

## Accesibilidad
- Contraste: ciruela/malva sobre nata/algodón cumple AA; no uses malva en texto < 14px sobre fondos de color saturado.
- Foco visible en todo interactivo (no hay estilo por defecto en los tokens: añade `outline: 2px solid var(--mm-frambuesa); outline-offset: 2px` en `:focus-visible`).
- Iconos decorativos `aria-hidden="true"`; botones solo-icono con `aria-label`.
- Objetivos táctiles ≥ 44px; estados con `aria-pressed`, `aria-checked`, `aria-invalid`, `role="status"` para avisos en tiempo real (p. ej. SignalR).
- Respeta `prefers-reduced-motion` en animaciones (corazones flotando, etc.).

## Integración con Blazor
- `tokens.css` global en `wwwroot/css`, referenciado en `App.razor`; estilos de cada componente en `.razor.css` (CSS aislado) usando solo variables `--mm-*`.
- Un componente Razor por patrón de la tabla (`MmButton`, `MmChip`, `MmVideoCard`, `MmToast`...) con parámetros tipados (`Variant`, `Pressed`, `EventCallback`). Ver skills `blazor` y `signalr` para estado y tiempo real.
- Las fuentes se cargan vía el `@import` de Google Fonts de `tokens.css`; si se quiere evitar petición externa, autoalojarlas.

## Flujo
1. Identifica los componentes de la tabla que cubren la pantalla; abre el `.dc.html` de referencia correspondiente.
2. Implementa con tokens/clases; si falta algo, propón el componente nuevo con los mismos tokens y avísalo.
3. Antes de terminar, verifica las 6 reglas obligatorias y la sección de accesibilidad, y reporta desviaciones como `archivo:línea`.
