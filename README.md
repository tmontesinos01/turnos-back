# MYV — Backend del Portal de Reservas Online

API REST en .NET 10 para la gestión de solicitudes de turnos de la clínica MYV (único profesional).
Stack: ASP.NET Core + EF Core 10 + PostgreSQL 17 + ASP.NET Core Identity + JWT.

Documentación completa del proyecto (modelo, reglas, endpoints con ejemplos, decisiones y pendientes): [docs/PROYECTO.md](docs/PROYECTO.md).

## Requisitos

- .NET SDK 10.0.4xx
- Docker Desktop (para PostgreSQL local)
- `dotnet tool restore` (restaura `dotnet-ef` 10.x como herramienta local)

## Levantar el entorno

```powershell
docker compose up -d        # PostgreSQL 17 en localhost:5433 (db `myv`, user/pass `myv`/`myv_dev_password`, solo dev)
```

> **Nota:** el puerto 5432 ya estaba ocupado en esta máquina, por eso el compose expone **5433**.

### User-secrets (obligatorios)

La clave JWT y las contraseñas de seed nunca se commitean:

```powershell
cd src/MYV.Api
dotnet user-secrets set "Jwt:Key" "<clave-de-al-menos-32-bytes>"
dotnet user-secrets set "Seed:AdminPassword" "Admin123!"
dotnet user-secrets set "Seed:ReceptionPassword" "Recep123!"
dotnet user-secrets set "Seed:PatientPassword" "Paciente123!"
```

La API **falla al iniciar** si falta `Jwt:Key` o tiene menos de 32 bytes. Si falta una contraseña de seed, ese usuario no se crea (warning en el log).

### Migraciones

```powershell
dotnet tool restore
dotnet ef database update -p src/MYV.Repository -s src/MYV.Api
```

La migración inicial `InitialCreate` vive en `src/MYV.Repository/Migrations`. Para generarla de nuevo en tiempo de diseño se puede usar la variable `MYV_CONNECTION` (factory `DesignTimeDbContextFactory`).

### Correr la API

```powershell
dotnet run --project src/MYV.Api
```

Swagger UI (solo Development): `https://localhost:7xxx/swagger` (ver puerto en la consola).

Al iniciar en Development el seeder crea (idempotente, sin auto-migrar; si hay migraciones pendientes solo avisa):

- Roles: `Admin`, `Reception`, `Patient` (los roles se crean siempre, en cualquier entorno).
- 6 servicios: Consulta odontológica (30'), Limpieza dental (45'), Blanqueamiento dental (60'),
  Ortodoncia (45'), Implantes dentales (60'), Estética facial (45').
- Agenda: Lun–Vie 09:00–13:00 y 15:00–19:00, Sáb 09:00–12:00 (hora local).
- Usuarios: `admin@myv.local` (Admin), `recepcion@myv.local` (Reception), `paciente@myv.local` (Patient).

## Tests

```powershell
dotnet test tests/MYV.UnitTests          # sin base de datos
dotnet test tests/MYV.IntegrationTests   # requiere Postgres (base myv_test)
```

Los tests de integración usan la variable `MYV_TEST_CONNECTION` o, por defecto,
`Host=localhost;Port=5433;Database=myv_test;Username=myv;Password=myv_dev_password`.
Si Postgres no está disponible fallan con un mensaje claro (no se saltean).

## Arquitectura

```
src/MYV.Entities      # modelo de dominio (transiciones de Appointment, DomainException)
src/MYV.Repository    # EF Core + Npgsql, repositorios, UnitOfWork Serializable, seeders
src/MYV.Services      # lógica de negocio por feature + DTOs
src/MYV.Api           # controllers (sin lógica), auth/JWT, exception handler, worker, Swagger
tests/MYV.UnitTests / tests/MYV.IntegrationTests
```

Referencias: Api → Services → Repository → Entities (Api también referencia Repository solo para DI/seeder).
Las entidades nunca se exponen: los controllers solo devuelven DTOs.

## Roles y permisos

| Rol | Permisos |
|---|---|
| Anónimo | register, login, catálogo de servicios, disponibilidad |
| `Patient` | crear solicitudes, ver/cancelar las propias (solo Pending) |
| `Reception`, `Admin` | listar solicitudes y agenda, aprobar, rechazar, cancelar, gestionar disponibilidad y bloqueos |

Policies: `PatientOnly` (Patient) y `StaffOnly` (Admin o Reception). Un paciente que
pide la solicitud de otro recibe **404** (no se revela la existencia). Paciente en
endpoint admin → **403**; sin token → **401**.

## Estados de una solicitud

`Pending` → `Approved` | `Rejected` | `Cancelled` | `Expired`. Los estados Rejected,
Cancelled y Expired son finales. Las transiciones inválidas lanzan `DomainException` (409).

## Políticas de negocio

- **Pendientes no bloquean:** una solicitud `Pending` no resta disponibilidad; dos pacientes
  pueden pedir el mismo slot. El staff ve el conflicto al aprobar (409 con detalle en `extensions.conflicts`).
- **Vencimiento:** una `Pending` cuyo `StartAt` ya pasó se marca `Expired`
  (`ExpirationReason = "Start time passed without review"`) por el worker `PendingExpirationWorker`
  (cada `Clinic:PendingExpirationCheckMinutes`, desactivable con `PendingExpirationEnabled`)
  o de forma diferida si alguien intenta aprobarla.
- **Slots:** `StartAt` debe ser exactamente un slot de `GET /api/availability`
  (cada `SlotIntervalMinutes` dentro de la agenda, sin pasado ni solapados con aprobados/bloqueos).
- **Horizonte:** no se puede reservar a más de `MaxBookingDaysAhead` (60) días.
- **Cancelación:** paciente solo sus `Pending`; staff cancela `Pending` o `Approved` futuros.
- **Agenda:** `PUT /api/admin/availability` reemplaza todas las franjas en una sola transacción;
  los turnos aprobados existentes no se modifican. Un bloqueo que solape aprobados → 409 con conflictos.
- **Concurrencia:** toda escritura que afecta la agenda corre en una transacción
  `Serializable` (`UnitOfWork.ExecuteSerializableAsync`). Ante Postgres `40001` se reintenta
  hasta 3 veces con backoff; agotado → `SerializationRetryExhaustedException` → 409.

## Zona horaria y formato de fechas

- Todo `DateTime` se guarda en UTC (`timestamptz`). La agenda se define en hora local
  (`Clinic:TimeZoneId`, por defecto `America/Argentina/Buenos_Aires`).
- Entrada de fechas-hora: `DateTimeOffset` (se convierte a UTC). Parámetro `date` de
  disponibilidad/filtros: `DateOnly` interpretado en la zona de la clínica.
- La lógica de negocio usa `TimeProvider` (en tests se fija con `FakeTimeProvider`);
  el emisor de JWT usa `DateTime.UtcNow` para no depender del reloj de negocio.

## Endpoints

| Método | Ruta | Rol | Códigos principales |
|---|---|---|---|
| POST | `/api/auth/register` | Anónimo | 200, 400, 409, 422 |
| POST | `/api/auth/login` | Anónimo | 200, 400, 422 |
| GET | `/api/services` | Anónimo | 200 |
| GET | `/api/services/{id}` | Anónimo | 200, 404 |
| GET | `/api/availability?serviceId&date` | Anónimo | 200, 400, 404 |
| POST | `/api/appointments/requests` | Patient | 201, 400, 401, 403, 404, 409, 422 |
| GET | `/api/appointments/requests/me` | Patient | 200, 401, 403 |
| GET | `/api/appointments/requests/{id}` | Dueño o Staff | 200, 401, 404 |
| PATCH | `/api/appointments/requests/{id}/cancel` | Patient dueño | 200, 401, 403, 404, 409 |
| GET | `/api/admin/appointments/requests?status&date&serviceId` | Staff | 200, 401, 403 |
| GET | `/api/admin/appointments?from&to` | Staff | 200, 401, 403 |
| PATCH | `/api/admin/appointments/requests/{id}/approve` | Staff | 200, 401, 403, 404, 409 |
| PATCH | `/api/admin/appointments/requests/{id}/reject` | Staff | 200, 400, 401, 403, 404, 409 |
| PATCH | `/api/admin/appointments/{id}/cancel` | Staff | 200, 401, 403, 404, 409 |
| GET/PUT | `/api/admin/availability` | Staff | 200, 401, 403, 422 |
| GET/POST | `/api/admin/availability/blocked-times` | Staff | 200/201, 401, 403, 409, 422 |
| DELETE | `/api/admin/availability/blocked-times/{id}` | Staff | 204, 401, 403, 404 |

Errores: `ProblemDetails`. 400 validación de modelo, 401 sin JWT, 403 sin permisos,
404 no encontrado, 409 conflicto/transición inválida, 422 regla de negocio, 500 genérico sin detalles.
