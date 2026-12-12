using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace MYV.IntegrationTests;

/// <summary>
/// Tests de integración contra PostgreSQL real. Corren en serie (collection MyvDb).
/// El reloj de negocio está fijado en lunes 2030-01-07 08:00 hora Buenos Aires.
/// </summary>
[Collection("MyvDb")]
public class MyvApiTests
{
    private readonly MyvFixture _fixture;
    private readonly HttpClient _client;

    // Próximo lunes hábil: 2030-01-14, 09:00 local = 12:00 UTC (servicio de 30 min).
    private const string SlotStart = "2030-01-14T12:00:00Z";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public MyvApiTests(MyvFixture fixture)
    {
        _fixture = fixture;
        _client = fixture.Factory.CreateClient();
    }

    private HttpClient Anon() => _fixture.Factory.CreateClient();

    private async Task<HttpClient> AsStaffAsync()
    {
        var client = _fixture.Factory.CreateClient();
        var token = await LoginAsync(client, "admin@test.local", "Admin123!");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<HttpClient> AsPatientAsync(string email, string document)
    {
        var client = _fixture.Factory.CreateClient();
        var register = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email,
            password = "Paciente123!",
            firstName = "Test",
            lastName = "Patient",
            documentNumber = document,
            phone = "+541100000000"
        });
        register.EnsureSuccessStatusCode();
        var token = (await register.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString()!;
    }

    private async Task<Guid> CreatePendingAsync(HttpClient patient, string start = SlotStart, Guid? serviceId = null)
    {
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = serviceId ?? _fixture.ActiveServiceId,
            startAt = start,
            patientNotes = "test"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("Pending", body.GetProperty("status").GetString());
        return body.GetProperty("id").GetGuid();
    }

    [Fact]
    public async Task Services_ListaServiciosActivos_SinToken()
    {
        var response = await Anon().GetAsync("/api/services");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var services = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.DoesNotContain(services.EnumerateArray(), s => s.GetProperty("name").GetString() == "Servicio inactivo");
    }

    [Fact]
    public async Task Availability_DevuelveSlotsUtc()
    {
        var response = await Anon().GetAsync(
            $"/api/availability?serviceId={_fixture.ActiveServiceId}&date=2030-01-14");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("America/Argentina/Buenos_Aires", body.GetProperty("timeZone").GetString());
        var slots = body.GetProperty("slots");
        Assert.True(slots.GetArrayLength() > 0);
        Assert.Equal("2030-01-14T12:00:00+00:00", slots[0].GetProperty("startAt").GetString());
    }

    [Fact]
    public async Task CrearSolicitud_201Pending()
    {
        var patient = await AsPatientAsync("p1@test.local", "DOC-001");
        await CreatePendingAsync(patient, "2030-01-14T13:00:00Z"); // 10:00 local
    }

    [Fact]
    public async Task CrearSolicitud_SinToken_401()
    {
        var response = await Anon().PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = _fixture.ActiveServiceId,
            startAt = "2030-01-14T13:30:00Z"
        });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CrearSolicitud_FechaPasada_422()
    {
        var patient = await AsPatientAsync("p2@test.local", "DOC-002");
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = _fixture.ActiveServiceId,
            startAt = "2030-01-06T12:00:00Z" // lunes anterior al "now" fijo
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CrearSolicitud_ServicioInactivo_422()
    {
        var patient = await AsPatientAsync("p3@test.local", "DOC-003");
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = _fixture.InactiveServiceId,
            startAt = "2030-01-14T14:00:00Z" // 11:00 local
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task CrearSolicitud_ServicioInexistente_404()
    {
        var patient = await AsPatientAsync("p4@test.local", "DOC-004");
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = Guid.NewGuid(),
            startAt = "2030-01-14T14:00:00Z"
        });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CrearSolicitud_FueraDeAgenda_422()
    {
        var patient = await AsPatientAsync("p5@test.local", "DOC-005");
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = _fixture.ActiveServiceId,
            startAt = "2030-01-13T12:00:00Z" // domingo
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Aprobar_SolicitudDisponible_200Approved()
    {
        var patient = await AsPatientAsync("p6@test.local", "DOC-006");
        var id = await CreatePendingAsync(patient, "2030-01-14T15:00:00Z"); // 12:00 local
        var staff = await AsStaffAsync();

        var response = await staff.PatchAsync($"/api/admin/appointments/requests/{id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("Approved", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Aprobar_ConflictoConAprobado_409()
    {
        var patientA = await AsPatientAsync("p7a@test.local", "DOC-007A");
        var patientB = await AsPatientAsync("p7b@test.local", "DOC-007B");
        var idA = await CreatePendingAsync(patientA, "2030-01-14T18:00:00Z");
        var idB = await CreatePendingAsync(patientB, "2030-01-14T18:00:00Z"); // mismo slot
        var staff = await AsStaffAsync();

        Assert.Equal(HttpStatusCode.OK,
            (await staff.PatchAsync($"/api/admin/appointments/requests/{idA}/approve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await staff.PatchAsync($"/api/admin/appointments/requests/{idB}/approve", null)).StatusCode);
    }

    [Fact]
    public async Task AprobacionesConcurrentes_SoloUnaGana()
    {
        var patientA = await AsPatientAsync("p8a@test.local", "DOC-008A");
        var patientB = await AsPatientAsync("p8b@test.local", "DOC-008B");
        var idA = await CreatePendingAsync(patientA, "2030-01-14T21:00:00Z");
        var idB = await CreatePendingAsync(patientB, "2030-01-14T21:00:00Z"); // mismo slot

        var staffA = await AsStaffAsync();
        var staffB = await AsStaffAsync();

        var results = await Task.WhenAll(
            staffA.PatchAsync($"/api/admin/appointments/requests/{idA}/approve", null),
            staffB.PatchAsync($"/api/admin/appointments/requests/{idB}/approve", null));

        var statuses = results.Select(r => r.StatusCode).OrderBy(s => s).ToArray();
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, statuses);

        // En base queda un solo Approved para ese slot.
        var agenda = await staffA.GetAsync("/api/admin/appointments?from=2030-01-14T00:00:00Z&to=2030-01-15T00:00:00Z");
        var approved = (await agenda.Content.ReadFromJsonAsync<JsonElement>(Json)).EnumerateArray()
            .Where(a => a.GetProperty("startAt").GetString() == "2030-01-14T21:00:00+00:00")
            .ToList();
        Assert.Single(approved);
    }

    [Fact]
    public async Task PacienteB_NoVe_SolicitudDeA()
    {
        var patientA = await AsPatientAsync("p9a@test.local", "DOC-009A");
        var patientB = await AsPatientAsync("p9b@test.local", "DOC-009B");
        var id = await CreatePendingAsync(patientA, "2030-01-14T20:00:00Z");

        var response = await patientB.GetAsync($"/api/appointments/requests/{id}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        var own = await patientA.GetAsync($"/api/appointments/requests/{id}");
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Fact]
    public async Task Paciente_EnEndpointAdmin_403()
    {
        var patient = await AsPatientAsync("p10@test.local", "DOC-010");
        var id = await CreatePendingAsync(patient, "2030-01-14T19:00:00Z");

        var response = await patient.PatchAsync($"/api/admin/appointments/requests/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Rechazar_Pending_200Rejected_RechazadaNoSePuedeAprobar()
    {
        var patient = await AsPatientAsync("p11@test.local", "DOC-011");
        var id = await CreatePendingAsync(patient, "2030-01-14T13:30:00Z"); // 10:30 local
        var staff = await AsStaffAsync();

        // Rechazar sin motivo -> 400
        var noReason = await staff.PatchAsJsonAsync($"/api/admin/appointments/requests/{id}/reject", new { });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var rejected = await staff.PatchAsJsonAsync($"/api/admin/appointments/requests/{id}/reject", new { reason = "No hay lugar" });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);
        var body = await rejected.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("Rejected", body.GetProperty("status").GetString());
        Assert.Equal("No hay lugar", body.GetProperty("rejectionReason").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("reviewedByUserId").GetString()));

        // Aprobar una rechazada -> 409
        var approve = await staff.PatchAsync($"/api/admin/appointments/requests/{id}/approve", null);
        Assert.Equal(HttpStatusCode.Conflict, approve.StatusCode);
    }

    [Fact]
    public async Task Bloqueo_SacaElSlot_CrearDevuelve422()
    {
        var staff = await AsStaffAsync();
        // Miércoles 2030-01-15, bloqueo 09:00-10:00 local = 12:00-13:00 UTC.
        var blocked = await staff.PostAsJsonAsync("/api/admin/availability/blocked-times", new
        {
            startAt = "2030-01-15T12:00:00Z",
            endAt = "2030-01-15T13:00:00Z",
            reason = "bloqueo test"
        });
        Assert.Equal(HttpStatusCode.Created, blocked.StatusCode);

        // El slot ya no aparece en disponibilidad.
        var avail = await Anon().GetAsync(
            $"/api/availability?serviceId={_fixture.ActiveServiceId}&date=2030-01-15");
        var slots = (await avail.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("slots");
        Assert.DoesNotContain(slots.EnumerateArray(),
            s => s.GetProperty("startAt").GetString() == "2030-01-15T12:00:00+00:00");

        // Crear una solicitud en ese horario -> 422 (no es un slot válido).
        var patient = await AsPatientAsync("p12@test.local", "DOC-012");
        var response = await patient.PostAsJsonAsync("/api/appointments/requests", new
        {
            serviceId = _fixture.ActiveServiceId,
            startAt = "2030-01-15T12:00:00Z"
        });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Paciente_CancelaSuPending_200_SegundaVez409()
    {
        var patient = await AsPatientAsync("p13@test.local", "DOC-013");
        var id = await CreatePendingAsync(patient, "2030-01-14T14:00:00Z"); // 11:00 local

        var cancelled = await patient.PatchAsJsonAsync($"/api/appointments/requests/{id}/cancel", new { reason = "no puedo" });
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.Equal("Cancelled", (await cancelled.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("status").GetString());

        var again = await patient.PatchAsJsonAsync($"/api/appointments/requests/{id}/cancel", new { });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Admin_SinToken_401()
    {
        var response = await Anon().GetAsync("/api/admin/appointments/requests");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
