# Mimitos · sistema de diseño coquette

Sistema de diseño en tonos pastel para una web donde ver vídeos de YouTube juntos.

## Contenido

- `tokens.css`: colores, tipografías, espaciado, esquinas y sombras como variables CSS, más unas clases base (`.mm-btn`, `.mm-chip`, `.mm-input`, `.mm-card`). Puedes llevártelo tal cual a la web.
- `design/`: el código fuente de los tres tableros del lienzo:
  - `Main.dc.html`: los fundamentos.
  - `Componentes.dc.html`: los componentes.
  - `Sala.dc.html`: la pantalla de ejemplo.
  - `canvas.json`: la disposición de los tableros.

  Estos archivos usan el formato del editor de diseño (`<x-dc>`, `{{huecos}}`, `<sc-for>`). Se ven bien dentro del lienzo, pero un navegador no los renderiza por sí solo. Sirven como referencia de maquetación y estilos.

## Reglas rápidas

- El texto que va sobre un fondo pastel siempre es ciruela (`#5A2340`), nunca blanco.
- Usa frambuesa (`#B8436B`) como acento fuerte: como mucho un botón fuerte por pantalla.
- Pinyon Script es solo para adornar, con 4 palabras como mucho, y nunca en botones.
- Botones y chips van en forma de píldora y las tarjetas con esquinas de 20 a 28 px.
- Usa el borde discontinuo (`--mm-stitch`) como puntada para enmarcar y separar.
