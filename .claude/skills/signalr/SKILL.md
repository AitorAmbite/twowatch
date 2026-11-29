---
name: signalr
description: Diseño e implementación de SignalR (ASP.NET Core): hubs, grupos, clientes .NET/JS/Blazor, reconexión, autenticación, escalado con backplane y testing. Úsala al tocar hubs, HubConnection o tiempo real.
---

# SignalR

## Hubs
- Hubs **tipados**: `Hub<IClient>` con una interfaz de métodos que el servidor invoca en el cliente. Evita strings mágicos.
- El hub es transitorio: sin estado en campos. Estado compartido en servicios singleton thread-safe o en BD/caché.
- Lógica de negocio en servicios inyectados; el hub solo orquesta y valida.
- Enviar desde fuera del hub con `IHubContext<THub, TClient>`.
- Mensajes pequeños, DTOs/records versionables; configura `MaximumReceiveMessageSize`.

## Grupos y usuarios
- `Groups.AddToGroupAsync` en `OnConnectedAsync`; las pertenencias a grupo **no persisten** tras reconexión: reasígnalas.
- `Clients.User(id)` requiere `IUserIdProvider` coherente con tus claims.
- Valida en servidor que el usuario puede unirse al grupo/sala solicitado.

## Autenticación y seguridad
- `[Authorize]` en el hub y políticas en métodos sensibles.
- Con WebSockets el JWT va por query `access_token`: léelo solo en `OnMessageReceived` para la ruta del hub y no loguees URLs.
- CORS: orígenes explícitos con `AllowCredentials`, nunca `*`.
- Rate limiting / límites por conexión para evitar abuso.

## Cliente .NET / Blazor
- `HubConnectionBuilder().WithUrl(...).WithAutomaticReconnect().Build()`.
- Registra handlers (`On<T>`) **antes** de `StartAsync`.
- Maneja `Reconnecting`, `Reconnected`, `Closed`; tras reconectar, re-suscribe grupos y refresca estado.
- En Blazor: `IAsyncDisposable` → `await hub.DisposeAsync()`; actualiza UI con `await InvokeAsync(StateHasChanged)`.
- Server-side Blazor ya usa SignalR (circuito); no mezcles el hub propio con el circuito para estado de UI.

## Cliente JS
- `@microsoft/signalr`, mismas reglas: `withAutomaticReconnect()`, handlers antes de `start()`.

## Escalado
- Varias instancias → backplane (Redis) o Azure SignalR Service; sticky sessions si usas solo WebSockets sin backplane según el caso.
- Tras proxy/Docker: habilita WebSockets, aumenta timeouts y reenvía `X-Forwarded-*`.

## Streaming y rendimiento
- `IAsyncEnumerable<T>` / `ChannelReader<T>` para streams; respeta `CancellationToken`.
- Evita broadcast a `Clients.All` cuando basta un grupo.

## Tests
- Pruebas de integración con `WebApplicationFactory` y un `HubConnection` contra `TestServer`.
