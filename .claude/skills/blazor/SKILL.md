---
name: blazor
description: Convenciones y buenas prácticas para componentes Blazor (.NET 8+): render modes, ciclo de vida, estado, formularios, JS interop, rendimiento y seguridad. Úsala al crear o modificar archivos .razor, servicios de UI o páginas Blazor.
---

# Blazor

## Render modes (.NET 8+)
- Por defecto, **Static SSR**; añade interactividad solo donde haga falta con `@rendermode InteractiveServer | InteractiveWebAssembly | InteractiveAuto`.
- Aplica el render mode lo más abajo posible en el árbol (componente, no `App.razor`) salvo que toda la app sea interactiva.
- En Auto/WASM, el código del componente corre en el cliente: no pongas secretos ni acceso directo a BD; llama a APIs/servicios abstraídos por interfaz con implementación servidor y cliente.

## Componentes
- Un componente = un `.razor` + `.razor.cs` (partial) + `.razor.css` (CSS aislado) cuando supere ~50 líneas de lógica.
- `[Parameter]` solo para entrada; no mutes parámetros dentro del componente. Eventos hacia arriba con `EventCallback<T>`.
- `[EditorRequired]` en parámetros obligatorios. `@key` en listas con elementos que cambian de orden.
- Inyección con `[Inject]`/`@inject`; en `.razor.cs` prefiere `[Inject] private IFoo Foo { get; set; } = default!;`.

## Ciclo de vida
- Carga de datos en `OnInitializedAsync`; reacciona a cambios de parámetros en `OnParametersSet(Async)`.
- JS interop solo desde `OnAfterRenderAsync(bool firstRender)`.
- Implementa `IAsyncDisposable` para cancelar suscripciones, timers, `DotNetObjectReference` y conexiones SignalR.
- Usa `CancellationTokenSource` ligado al dispose para llamadas largas.
- `StateHasChanged()` solo si el cambio llega fuera del contexto de sincronización: `await InvokeAsync(StateHasChanged)`.

## Estado
- Estado compartido en servicios con `event Action OnChange` o `CascadingValue` para datos de solo lectura transversales.
- Servicios scoped = por circuito (Server) / por pestaña (WASM). Nunca singletons con datos de usuario.
- Persistir entre prerender e interactivo: `PersistentComponentState`.

## Formularios
- `EditForm` + `DataAnnotationsValidator` (o FluentValidation) y `OnValidSubmit`.
- Un modelo de formulario (`record`/clase) distinto de la entidad de dominio.
- Deshabilita el botón mientras se envía para evitar doble submit.

## Rendimiento
- `Virtualize` para listas largas; `ShouldRender` o `@key` para evitar renders innecesarios.
- Evita lambdas pesadas en bucles de render; no hagas trabajo en el cuerpo del markup.
- `StreamRendering` en SSR para páginas con datos lentos.

## Seguridad
- Nunca `MarkupString` con contenido de usuario sin sanear.
- `[Authorize]` / `AuthorizeView` en UI **y** autorización en servicios/API (la UI no es una barrera).
- Antiforgery activo en formularios SSR. No pongas tokens en query string.
- Valida en servidor todo lo que viene del cliente, también en WASM.

## Tests
- bUnit para componentes; prueba parámetros, eventos y render condicional.
