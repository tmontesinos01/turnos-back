# MYV — Portal de Reservas Online (Backend)

Documentación técnica y funcional del backend del módulo de reservas online del
**Centro Odontológico y Estética MYV**.

---

## 1. Resumen

API REST que permite a los pacientes consultar servicios y horarios libres y
**solicitar** turnos. Toda solicitud queda en estado `Pending` hasta que
recepción o administración la **apruebe** o **rechace**. Nunca se confirma un
turno automáticamente.

### Restricción principal del negocio

MYV tiene **un único profesional**. Por lo tanto existe **una única agenda**: no
hay selección de profesional, ni múltiples agendas, ni filtros por profesional.
El profesional se define por configuración (`Clinic:ProfessionalName`), no como
entidad.

---

## 2. Stack tecnológico

| Componente | Tecnología / versión |
|---|---|
| Runtime | .NET 10 (SDK 10.0.4xx) |
| Web API | ASP.NET Core 10 (controllers) |
| ORM | Entity Framework Core 10 + Npgsql 10.0.3 |
| Base de datos | PostgreSQL 17 (Docker en desarrollo) |
| Autenticación | ASP.NET Core Identity + JWT Bearer |
| Documentación API | Swashbuckle 10 (Swagger UI, solo Development) |
| Validación | DataAnnotations en DTOs + reglas de negocio en servicios |
| Tests | xUnit, WebApplicationFactory, FakeTimeProvider |
| Herramientas | `dotnet-ef` 10 como herramienta local (`.config/dotnet-tools.json`) |

---

## 3. Arquitectura

Solución `MYV.slnx` dividida en proyectos por capa:

```
src/
  MYV.Entities/      Modelo de datos (entidades, enums, DomainException)
  MYV.Repository/    Persistencia: DbContext, configuraciones EF, repositorios,
                     UnitOfWork (transacciones Serializable), migraciones, seeders
  MYV.Services/      Lógica de negocio separada por feature + DTOs
  MYV.Api/           Controllers (rutas), autenticación/autorización,
                     manejo global de errores, worker de vencimiento, Swagger
tests/
  MYV.UnitTests/         Tests sin base de datos
  MYV.IntegrationTests/  Tests HTTP contra PostgreSQL real
docs/
  PROYECTO.md        Este documento
```

### Dependencias entre capas

```
MYV.Api ──► MYV.Services ──► MYV.Repository ──► MYV.Entities
   └──────────────────────────► MYV.Repository (solo DI y seeders)
```

Principios:

- Los **controllers no tienen lógica**: reciben la petición, llaman a un servicio y devuelven un DTO.
- Las **entidades nunca se exponen** por HTTP; solo DTOs.
- Las **transiciones de estado** de un turno viven en la entidad `Appointment`.
- Toda **escritura que afecta la agenda** pasa por `IUnitOfWork.ExecuteSerializableAsync`.

### Servicios por feature (`MYV.Services`)

| Feature | Clases principales | Responsabilidad |
|---|---|---|
| `Auth` | `AuthService`, `JwtTokenGenerator` | Registro de pacientes, login, emisión de JWT |
| `Catalog` | `CatalogService` | Consulta de servicios |
| `Availability` | `AvailabilityService`, `AvailabilitySlotProvider`, `SlotCalculator` | Cálculo de horarios libres (única fuente de verdad) |
| `Appointments` | `AppointmentRequestService`, `AppointmentAdminService`, `PendingExpirationService` | Solicitudes del paciente, aprobación/rechazo/cancelación, vencimiento |
| `Agenda` | `AgendaAdminService` | Franjas semanales y bloqueos de agenda |
| `Common` | Excepciones, `ClinicOptions`, `ITimeZoneService`, `ICurrentUser` | Infraestructura compartida |

### Repositorios (`MYV.Repository`)

`IServiceRepository`, `IAppointmentRepository`, `IAvailabilityRepository`,
`IBlockedTimeRepository`, `IPatientRepository` y sus implementaciones, más
`IUnitOfWork`.

---

## 4. Modelo de datos

### ApplicationUser
Usuario de ASP.NET Core Identity. Roles: `Admin`, `Reception`, `Patient`.

### Patient
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| UserId | string | FK a usuario, **único** |
| FirstName / LastName | string | máx. 100 |
| DocumentNumber | string | **único** |
| Phone | string? | |
| CreatedAt | DateTime (UTC) | |

### Service
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| Name | string | **único** |
| Description | string? | |
| DurationMinutes | int | CHECK `> 0`; define la duración del turno |
| IsActive | bool | Solo los activos se pueden reservar |

### Appointment (solicitud / turno)
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| PatientId | Guid | FK (Restrict) |
| ServiceId | Guid | FK (Restrict) |
| StartAt / EndAt | DateTime (UTC) | CHECK `EndAt > StartAt`; `EndAt = StartAt + duración del servicio` |
| Status | enum (string) | Ver estados |
| PatientNotes | string? | máx. 1000 |
| CreatedAt / UpdatedAt | DateTime (UTC) | |
| ApprovedAt / RejectedAt / CancelledAt / ExpiredAt | DateTime? (UTC) | Fecha de cada acción |
| ReviewedByUserId | string? | Quién aprobó o rechazó |
| CancelledByUserId | string? | Quién canceló |
| RejectionReason / CancellationReason / ExpirationReason | string? | Motivos |

Índices: `(Status, StartAt)` y `(PatientId, StartAt)`. No hay `ProfessionalId`.

### ProfessionalAvailability (horario semanal)
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| DayOfWeek | enum | |
| StartTime / EndTime | TimeOnly (hora local) | CHECK `EndTime > StartTime` |
| IsActive | bool | |

Se permiten varias franjas por día; no pueden superponerse (se valida en el servicio).

### ProfessionalBlockedTime (bloqueo de agenda)
| Campo | Tipo | Notas |
|---|---|---|
| Id | Guid | PK |
| StartAt / EndAt | DateTime (UTC) | CHECK `EndAt > StartAt` |
| Reason | string? | Vacaciones, feriado, ausencia… |
| CreatedAt | DateTime (UTC) | |
| CreatedByUserId | string? | |

---

## 5. Estados de una solicitud

```
            ┌──────────► Approved ──► Cancelled
            │
 Pending ───┼──────────► Rejected   (final)
            ├──────────► Cancelled  (final)
            └──────────► Expired    (final)
```

| Estado | Significado |
|---|---|
| `Pending` | Solicitud creada por el paciente, sin revisar. **No es un turno confirmado.** |
| `Approved` | Turno confirmado por recepción/administración. Ocupa la agenda. |
| `Rejected` | Rechazada con motivo. Final: para reintentar hay que crear otra solicitud. |
| `Cancelled` | Cancelada por el paciente (solo Pending) o por staff. Final. |
| `Expired` | Pending cuyo horario pasó sin revisión. Final. |

Cualquier transición inválida lanza `DomainException` y la API responde **409**.

---

## 6. Reglas de negocio

### Disponibilidad
- Se generan horarios cada `SlotIntervalMinutes` (15 por defecto) dentro de cada franja activa del día, siempre que `inicio + duración ≤ fin de franja`.
- Se descartan horarios que:
  - ya pasaron,
  - superan `MaxBookingDaysAhead` (60 días),
  - se superponen con un turno **Approved**,
  - se superponen con un **bloqueo**.
- Regla de superposición: `a.Start < b.End && b.Start < a.End`.
- Las solicitudes **Pending no restan disponibilidad**.

### Crear solicitud
1. El cliente envía solo `ServiceId`, `StartAt` y `PatientNotes` (opcional).
2. El paciente se obtiene del JWT (claim `sub`); nunca del body.
3. El servicio debe existir (404) y estar activo (422).
4. `StartAt` debe ser futuro y estar dentro del horizonte (422).
5. `StartAt` debe coincidir **exactamente** con un horario calculado por el backend (422). El frontend no decide el horario.
6. `EndAt` se calcula con la duración real del servicio.
7. El paciente no puede tener otra solicitud Pending/Approved superpuesta (409).
8. Se guarda como `Pending` dentro de una transacción Serializable.

### Aprobar (solo Reception/Admin)
Dentro de una transacción Serializable:
1. La solicitud debe existir (404) y estar `Pending` (409).
2. Si su horario ya pasó, se marca `Expired` y se responde 409.
3. Se revalida que siga dentro de la agenda y sin superposición con turnos aprobados o bloqueos (409 con detalle de conflictos).
4. Se pasa a `Approved` y se registra `ReviewedByUserId` y `ApprovedAt`.

### Rechazar (solo Reception/Admin)
Solo `Pending`. Motivo obligatorio (máx. 500). Se registra revisor y fecha.

### Cancelar
| Quién | Qué puede cancelar |
|---|---|
| Patient | Solo sus solicitudes `Pending` |
| Reception / Admin | `Pending` o `Approved` cuyo horario no haya pasado; motivo opcional |

### Política de solicitudes pendientes
- Una Pending **no bloquea** la agenda: dos pacientes pueden pedir el mismo horario.
- El conflicto se resuelve al aprobar: la primera aprobación gana, la segunda recibe 409.
- **Vencimiento:** `PendingExpirationWorker` corre cada `PendingExpirationCheckMinutes` (15) y marca como `Expired` las Pending cuyo `StartAt` ya pasó, con `ExpiredAt` y `ExpirationReason = "Start time passed without review"`. También vencen de forma diferida si alguien intenta aprobarlas. Se puede desactivar con `PendingExpirationEnabled = false`.

### Agenda y bloqueos
- `PUT /api/admin/availability` reemplaza todas las franjas en una sola transacción y valida que no se superpongan. Los turnos ya aprobados no se modifican.
- Un bloqueo debe empezar en el futuro y tener `EndAt > StartAt` (422).
- Si un bloqueo se superpone con turnos aprobados responde **409** con la lista de conflictos.

---

## 7. Concurrencia e integridad

**Problema:** dos recepcionistas aprueban al mismo tiempo dos solicitudes que ocupan el mismo horario.

**Solución:**
- Toda escritura que afecta la agenda (crear, aprobar, rechazar, cancelar, vencer solicitudes; actualizar franjas; crear o borrar bloqueos) corre en `UnitOfWork.ExecuteSerializableAsync` con aislamiento **Serializable**.
- PostgreSQL detecta la dependencia entre ambas transacciones y aborta una con el error `40001`.
- La transacción abortada se **reintenta** (hasta 3 intentos, con espera breve y aleatoria). Como cada intento recarga los datos, el reintento ve el turno ya aprobado y responde **409**.
- Si se agotan los reintentos se lanza `SerializationRetryExhaustedException`, que la API traduce a 409.
- Restricciones de base de datos (CHECK, UNIQUE, FK) protegen la integridad aun ante errores de código.

Cubierto por el test de integración `AprobacionesConcurrentes_SoloUnaGana`: dos aprobaciones en paralelo resultan en exactamente un 200, un 409 y un único `Approved` en la base.

> **Requisito para mantener la garantía:** cualquier código nuevo que escriba turnos o agenda debe usar `ExecuteSerializableAsync`.

---

## 8. Zona horaria

- Todas las fechas-hora se guardan en **UTC** (`timestamptz`).
- La agenda semanal se define en **hora local** (`TimeOnly`) de la clínica.
- Zona configurable: `Clinic:TimeZoneId` (por defecto `America/Argentina/Buenos_Aires`).
- Las fechas-hora de entrada son `DateTimeOffset` y se convierten a UTC.
- El parámetro `date` (disponibilidad y filtros) es un `DateOnly` interpretado en la zona de la clínica.
- La respuesta de disponibilidad incluye `StartAt`/`EndAt` en UTC, `LocalStart` (HH:mm local) y `TimeZone`.
- La lógica de negocio usa `TimeProvider` para poder fijar el reloj en tests.

---

## 9. Seguridad y autorización

- Autenticación con **JWT Bearer** (`Authorization: Bearer {token}`), emitido por `/api/auth/login` o `/api/auth/register`.
- Claims: `sub` (id de usuario), `email`, rol.
- Policies:
  - `PatientOnly` → rol `Patient`.
  - `StaffOnly` → rol `Admin` o `Reception`.
- El backend **nunca** confía en el rol ni en el `PatientId` enviados por el cliente.
- Un paciente que consulta una solicitud ajena recibe **404** (no se revela su existencia).
- La clave JWT (`Jwt:Key`, mínimo 32 bytes) y las contraseñas de seed se guardan en **user-secrets**, nunca en el repositorio. La API no arranca sin una clave válida.

| Rol | Permisos |
|---|---|
| Anónimo | Registrarse, iniciar sesión, consultar servicios y disponibilidad |
| Patient | Crear solicitudes, ver las propias, cancelar las propias en estado Pending |
| Reception | Listar solicitudes y agenda, aprobar, rechazar, cancelar, gestionar disponibilidad y bloqueos |
| Admin | Todas las operaciones administrativas |

---

## 10. Endpoints

### Auth
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| POST | `/api/auth/register` | Anónimo | 200, 400, 409 (email existente), 422 (contraseña inválida) |
| POST | `/api/auth/login` | Anónimo | 200, 400, 422 (credenciales inválidas) |

### Servicios
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| GET | `/api/services` | Anónimo | 200 (solo activos) |
| GET | `/api/services/{id}` | Anónimo | 200, 404 |

### Disponibilidad
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| GET | `/api/availability?serviceId={id}&date={yyyy-MM-dd}` | Anónimo | 200, 400, 404 |

### Solicitudes del paciente
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| POST | `/api/appointments/requests` | Patient | 201, 400, 401, 403, 404, 409, 422 |
| GET | `/api/appointments/requests/me` | Patient | 200, 401, 403 |
| GET | `/api/appointments/requests/{id}` | Dueño o staff | 200, 401, 404 |
| PATCH | `/api/appointments/requests/{id}/cancel` | Patient dueño | 200, 401, 403, 404, 409 |

### Administración de turnos
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| GET | `/api/admin/appointments/requests?status=&date=&serviceId=` | Staff | 200, 401, 403 |
| GET | `/api/admin/appointments?from=&to=` | Staff | 200, 401, 403 (turnos Approved del rango) |
| PATCH | `/api/admin/appointments/requests/{id}/approve` | Staff | 200, 401, 403, 404, 409 |
| PATCH | `/api/admin/appointments/requests/{id}/reject` | Staff | 200, 400, 401, 403, 404, 409 |
| PATCH | `/api/admin/appointments/{id}/cancel` | Staff | 200, 401, 403, 404, 409 |

### Administración de agenda
| Método | Ruta | Acceso | Respuestas |
|---|---|---|---|
| GET | `/api/admin/availability` | Staff | 200, 401, 403 |
| PUT | `/api/admin/availability` | Staff | 200, 400, 401, 403, 422 |
| GET | `/api/admin/availability/blocked-times` | Staff | 200 (bloqueos vigentes) |
| POST | `/api/admin/availability/blocked-times` | Staff | 201, 400, 401, 403, 409, 422 |
| DELETE | `/api/admin/availability/blocked-times/{id}` | Staff | 204, 401, 403, 404 |

### Ejemplos

**Login**
```http
POST /api/auth/login
Content-Type: application/json

{ "email": "paciente@myv.local", "password": "********" }
```
```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "expiresAt": "2026-12-11T14:00:00Z",
  "email": "paciente@myv.local",
  "roles": ["Patient"]
}
```

**Consultar disponibilidad**
```http
GET /api/availability?serviceId=3fa85f64-5717-4562-b3fc-2c963f66afa6&date=2030-01-07
```
```json
{
  "date": "2030-01-07",
  "serviceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "serviceName": "Consulta odontológica",
  "durationMinutes": 30,
  "timeZone": "America/Argentina/Buenos_Aires",
  "professionalName": "Profesional MYV",
  "slots": [
    { "startAt": "2030-01-07T12:00:00+00:00", "endAt": "2030-01-07T12:30:00+00:00", "localStart": "09:00" },
    { "startAt": "2030-01-07T12:15:00+00:00", "endAt": "2030-01-07T12:45:00+00:00", "localStart": "09:15" }
  ]
}
```

**Crear solicitud**
```http
POST /api/appointments/requests
Authorization: Bearer {token}
Content-Type: application/json

{
  "serviceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "startAt": "2030-01-07T12:00:00Z",
  "patientNotes": "Primera consulta."
}
```
Respuesta `201 Created`:
```json
{
  "id": "6b1f0c1e-...",
  "startAt": "2030-01-07T12:00:00+00:00",
  "endAt": "2030-01-07T12:30:00+00:00",
  "status": "Pending",
  "serviceId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "serviceName": "Consulta odontológica",
  "patientFirstName": "Paciente",
  "patientLastName": "Demo",
  "patientNotes": "Primera consulta.",
  "createdAt": "2030-01-05T10:00:00+00:00",
  "approvedAt": null,
  "reviewedByUserId": null
}
```

**Rechazar**
```http
PATCH /api/admin/appointments/requests/{id}/reject
Authorization: Bearer {token-staff}
Content-Type: application/json

{ "reason": "El profesional no atiende ese día." }
```

**Cancelar (paciente o staff)**
```json
{ "reason": "No puedo asistir." }
```

**Actualizar agenda**
```http
PUT /api/admin/availability
Content-Type: application/json

{
  "windows": [
    { "dayOfWeek": "Monday", "startTime": "09:00", "endTime": "13:00" },
    { "dayOfWeek": "Monday", "startTime": "15:00", "endTime": "19:00" }
  ]
}
```

**Crear bloqueo**
```json
{ "startAt": "2030-01-10T15:00:00Z", "endAt": "2030-01-10T18:00:00Z", "reason": "Licencia médica" }
```

**Error de conflicto (409)**
```json
{
  "status": 409,
  "title": "Conflicto",
  "detail": "El horario se solapa con un turno aprobado o un bloqueo.",
  "instance": "/api/admin/appointments/requests/6b1f0c1e-.../approve",
  "conflicts": [
    { "appointmentId": "...", "startAt": "...", "endAt": "...", "type": "approved_appointment" }
  ]
}
```

---

## 11. Manejo de errores

Todas las respuestas de error usan `ProblemDetails` (`GlobalExceptionHandler`).

| Código | Origen | Casos |
|---|---|---|
| 400 | Validación de modelo | Campos obligatorios faltantes, formatos inválidos |
| 401 | JWT | Sin token o token inválido |
| 403 | `ForbiddenException` / policies | Rol sin permiso, usuario sin paciente asociado |
| 404 | `NotFoundException` | Servicio, solicitud o bloqueo inexistente; solicitud ajena |
| 409 | `ConflictException` / `DomainException` | Horario ocupado, solicitud ya procesada, transición inválida, concurrencia |
| 422 | `BusinessRuleException` | Servicio inactivo, fecha pasada, fuera de agenda o del horizonte, credenciales inválidas |
| 500 | Cualquier otro error | Mensaje genérico, sin detalles internos (se registra en el log) |

---

## 12. Configuración

`src/MYV.Api/appsettings.json`:

| Clave | Valor por defecto | Descripción |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | (en `appsettings.Development.json`) | Conexión a PostgreSQL |
| `Jwt:Issuer` / `Jwt:Audience` | `MYV.Api` / `MYV.Client` | Emisor y audiencia del token |
| `Jwt:ExpirationMinutes` | 60 | Vigencia del token |
| `Jwt:Key` | **user-secrets** | Clave de firma (mín. 32 bytes) |
| `Clinic:TimeZoneId` | `America/Argentina/Buenos_Aires` | Zona horaria de atención |
| `Clinic:ProfessionalName` | `Profesional MYV` | Nombre del profesional (reemplazar por el real) |
| `Clinic:SlotIntervalMinutes` | 15 | Separación entre horarios ofrecidos |
| `Clinic:MaxBookingDaysAhead` | 60 | Anticipación máxima para reservar |
| `Clinic:PendingExpirationCheckMinutes` | 15 | Frecuencia del worker de vencimiento |
| `Clinic:PendingExpirationEnabled` | true | Activa el worker de vencimiento |
| `Seed:AdminPassword` / `Seed:ReceptionPassword` / `Seed:PatientPassword` | **user-secrets** | Contraseñas de usuarios de prueba (solo Development) |

---

## 13. Puesta en marcha (desarrollo)

```powershell
# 1. Base de datos (PostgreSQL 17 en localhost:5433)
docker compose up -d

# 2. Secretos
cd src/MYV.Api
dotnet user-secrets set "Jwt:Key" "<clave-de-al-menos-32-bytes>"
dotnet user-secrets set "Seed:AdminPassword" "<password>"
dotnet user-secrets set "Seed:ReceptionPassword" "<password>"
dotnet user-secrets set "Seed:PatientPassword" "<password>"
cd ../..

# 3. Migraciones
dotnet tool restore
dotnet ef database update -p src/MYV.Repository -s src/MYV.Api

# 4. Ejecutar
dotnet run --project src/MYV.Api --launch-profile https
```

Swagger UI: `https://localhost:7266/swagger` (perfil `https`) o `http://localhost:5196/swagger` (perfil `http`).

> El puerto 5433 se usa porque el 5432 puede estar ocupado por un PostgreSQL local. Se cambia en `docker-compose.yml` y `appsettings.Development.json`.

### Datos de prueba (solo Development)

Al arrancar en `Development`, si no hay migraciones pendientes, el seeder carga (idempotente):

- **Roles:** `Admin`, `Reception`, `Patient` (los roles se crean en cualquier entorno).
- **Servicios:**

  | Servicio | Duración |
  |---|---|
  | Consulta odontológica | 30 min |
  | Limpieza dental | 45 min |
  | Blanqueamiento dental | 60 min |
  | Ortodoncia | 45 min |
  | Implantes dentales | 60 min |
  | Estética facial | 45 min |

- **Agenda:** lunes a viernes 09:00–13:00 y 15:00–19:00; sábado 09:00–12:00 (hora local).
- **Usuarios:** `admin@myv.local` (Admin), `recepcion@myv.local` (Reception), `paciente@myv.local` (Patient, con paciente "Paciente Demo"). Si falta la contraseña en user-secrets, ese usuario no se crea.

En producción **no se cargan datos de prueba**; solo los roles.

### Nueva migración

```powershell
dotnet ef migrations add <Nombre> -p src/MYV.Repository -s src/MYV.Api
```

---

## 14. Testing

```powershell
dotnet test tests/MYV.UnitTests          # no requiere base de datos
dotnet test tests/MYV.IntegrationTests   # requiere PostgreSQL
```

- Los tests de integración usan `MYV_TEST_CONNECTION` o, por defecto, `Host=localhost;Port=5433;Database=myv_test;Username=myv;Password=myv_dev_password`.
- La base `myv_test` se recrea y migra automáticamente. Si PostgreSQL no está disponible, los tests fallan con un mensaje claro.
- El reloj se fija con `FakeTimeProvider` (lunes 2030-01-07 08:00, Buenos Aires).

| # | Caso | Test |
|---|---|---|
| 1–2 | Crear solicitud correctamente, en estado Pending | `CrearSolicitud_201Pending` |
| 3 | Rechazar fechas pasadas | `CrearSolicitud_FechaPasada_422`, `Compute_DiscardsSlotsInThePast` |
| 4 | Rechazar servicios inactivos | `CrearSolicitud_ServicioInactivo_422` |
| 5 | Rechazar horarios fuera de agenda | `CrearSolicitud_FueraDeAgenda_422`, `Compute_NoSlotsOutsideAvailability` |
| 6 | Superposición con aprobados | `Compute_DiscardsSlotsOverlappingApproved` |
| 7 | Bloqueos de agenda | `Compute_DiscardsSlotsOverlappingBlockedTimes`, `Bloqueo_SacaElSlot_CrearDevuelve422` |
| 8 | Cálculo de EndAt | `Compute_EndAtEqualsStartPlusDuration` |
| 9 | Aprobar solicitud disponible | `Aprobar_SolicitudDisponible_200Approved` |
| 10 | Impedir aprobación con conflicto | `Aprobar_ConflictoConAprobado_409` |
| 11 | Impedir doble aprobación concurrente | `AprobacionesConcurrentes_SoloUnaGana` |
| 12 | Rechazar solicitudes | `Rechazar_Pending_200Rejected_RechazadaNoSePuedeAprobar`, tests de transiciones |
| 13 | Paciente no ve solicitudes ajenas | `PacienteB_NoVe_SolicitudDeA` |
| 14 | Paciente no puede aprobar | `Paciente_EnEndpointAdmin_403` |
| 15 | Zona horaria | `Compute_LocalMidnightMapsToNextUtcDay`, `Availability_DevuelveSlotsUtc` |

Adicionales: sin token → 401, servicio inexistente → 404, cancelación del paciente, horizonte máximo de reserva.

---

## 15. Decisiones técnicas

| Decisión | Motivo |
|---|---|
| Proyectos separados por capa | Las referencias del compilador impiden saltear capas |
| Profesional único por configuración | Evita modelar multi-profesional |
| Serializable + reintentos (sin restricción de exclusión) | Garantiza la ausencia de superposiciones sin extensiones de PostgreSQL |
| Pending no bloquea la agenda | Evita que solicitudes sin revisar acaparen horarios |
| Vencimiento solo cuando pasa el horario | Regla simple y documentada, sin bloqueos temporales arbitrarios |
| El backend valida el horario exacto | No se confía en horarios calculados por el frontend |
| DataAnnotations en vez de FluentValidation | Evita dependencias innecesarias |
| Solicitud ajena → 404 | No revela la existencia de datos de otros pacientes |
| JWT emitido con `DateTime.UtcNow` | Los tokens no dependen del reloj de negocio que se fija en tests |
| `DesignTimeDbContextFactory` | `dotnet ef` funciona sin necesitar la clave JWT |

---

## 16. Pendientes y riesgos conocidos

- **Avisos de seguridad en Identity 10.0.15** (GHSA-fq9x-gv3c-8fxr, GHSA-47j5-f64q-w7xc, GHSA-jhxf-6qff-p2jg; denegación de servicio). La versión corregida, 10.0.16, se publicó el 2026-12-08: actualizar cuando cumpla 7 días (desde el 2026-12-15).
- **Reglas de concurrencia:** cualquier escritura nueva sobre turnos o agenda debe usar `ExecuteSerializableAsync`; de lo contrario se pierde la garantía.
- **Pendientes sin disponibilidad:** al aprobarse otra solicitud, las Pending superpuestas siguen en Pending hasta que staff las rechace o venzan.
- **Cambios de agenda:** modificar franjas o crear bloqueos no altera turnos ya aprobados.
- `Clinic:ProfessionalName` debe configurarse con el nombre real antes de producción.
- La clave JWT y la cadena de conexión de producción deben configurarse por variables de entorno o un gestor de secretos.
