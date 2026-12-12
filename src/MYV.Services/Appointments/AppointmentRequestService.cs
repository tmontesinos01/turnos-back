using Microsoft.Extensions.Options;
using MYV.Entities.Appointments;
using MYV.Repository.Repositories;
using MYV.Repository.UnitOfWork;
using MYV.Services.Appointments.Dtos;
using MYV.Services.Availability;
using MYV.Services.Common;

namespace MYV.Services.Appointments;

/// <summary>Operaciones del paciente sobre sus propias solicitudes.</summary>
public class AppointmentRequestService
{
    private readonly IUnitOfWork _uow;
    private readonly IServiceRepository _services;
    private readonly IAppointmentRepository _appointments;
    private readonly IPatientRepository _patients;
    private readonly AvailabilitySlotProvider _slotProvider;
    private readonly ITimeZoneService _timeZone;
    private readonly TimeProvider _timeProvider;
    private readonly ICurrentUser _currentUser;
    private readonly ClinicOptions _clinic;

    public AppointmentRequestService(
        IUnitOfWork uow,
        IServiceRepository services,
        IAppointmentRepository appointments,
        IPatientRepository patients,
        AvailabilitySlotProvider slotProvider,
        ITimeZoneService timeZone,
        TimeProvider timeProvider,
        ICurrentUser currentUser,
        IOptions<ClinicOptions> clinic)
    {
        _uow = uow;
        _services = services;
        _appointments = appointments;
        _patients = patients;
        _slotProvider = slotProvider;
        _timeZone = timeZone;
        _timeProvider = timeProvider;
        _currentUser = currentUser;
        _clinic = clinic.Value;
    }

    public async Task<AppointmentDetailResponseDto> CreateAsync(CreateAppointmentRequestDto dto, CancellationToken ct = default)
    {
        var patient = await GetCurrentPatientAsync(ct);
        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var service = await _services.GetByIdAsync(dto.ServiceId, c)
                    ?? throw new NotFoundException($"Servicio {dto.ServiceId} no encontrado.");
                if (!service.IsActive)
                    throw new BusinessRuleException("El servicio no está activo.");

                var startUtc = dto.StartAt.UtcDateTime;
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                var localDate = _timeZone.LocalDateOf(startUtc);
                var todayLocal = _timeZone.LocalDateOf(now);

                if (startUtc < now)
                    throw new BusinessRuleException("No se puede solicitar un turno en el pasado.");
                if (localDate > todayLocal.AddDays(_clinic.MaxBookingDaysAhead))
                    throw new BusinessRuleException($"No se puede reservar con más de {_clinic.MaxBookingDaysAhead} días de anticipación.");

                // Misma lógica que GET /api/availability: el StartAt debe ser un slot exacto.
                var slots = await _slotProvider.ComputeSlotsAsync(service.DurationMinutes, localDate, c);
                if (!SlotCalculator.IsExactSlot(startUtc, slots))
                    throw new BusinessRuleException("El horario solicitado no corresponde a un turno disponible.");

                var endUtc = startUtc.AddMinutes(service.DurationMinutes);
                var patientOverlap = await _appointments.ListOverlappingAsync(startUtc, endUtc,
                    new[] { AppointmentStatus.Pending, AppointmentStatus.Approved }, ct: c);
                if (patientOverlap.Any(a => a.PatientId == patient.Id))
                    throw new ConflictException("Ya tenés una solicitud o turno que se solapa con ese horario.");

                var appointment = new Appointment
                {
                    Id = Guid.NewGuid(),
                    PatientId = patient.Id,
                    ServiceId = service.Id,
                    StartAt = startUtc,
                    EndAt = endUtc,
                    PatientNotes = dto.PatientNotes,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                _appointments.Add(appointment);
                return AppointmentMapping.ToDetail(new Appointment
                {
                    Id = appointment.Id,
                    PatientId = patient.Id,
                    Patient = patient,
                    ServiceId = service.Id,
                    Service = service,
                    StartAt = appointment.StartAt,
                    EndAt = appointment.EndAt,
                    PatientNotes = appointment.PatientNotes,
                    CreatedAt = appointment.CreatedAt,
                    UpdatedAt = appointment.UpdatedAt,
                });
            }, ct);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo crear la solicitud por concurrencia; intentá de nuevo.");
        }
    }

    public async Task<IReadOnlyList<AppointmentResponseDto>> ListMineAsync(CancellationToken ct = default)
    {
        var patient = await GetCurrentPatientAsync(ct);
        var list = await _appointments.ListByPatientAsync(patient.Id, ct);
        return list.Select(AppointmentMapping.ToResponse).ToList();
    }

    public async Task<AppointmentDetailResponseDto> GetMineAsync(Guid id, bool isStaff, CancellationToken ct = default)
    {
        var appointment = await _appointments.GetByIdAsync(id, ct)
            ?? throw new NotFoundException($"Solicitud {id} no encontrada.");
        if (!isStaff)
        {
            var patient = await GetCurrentPatientAsync(ct);
            if (appointment.PatientId != patient.Id)
                throw new NotFoundException($"Solicitud {id} no encontrada."); // no revelar existencia
        }
        return AppointmentMapping.ToDetail(appointment);
    }

    public async Task<AppointmentDetailResponseDto> CancelMineAsync(Guid id, CancelAppointmentRequestDto dto, CancellationToken ct = default)
    {
        var patient = await GetCurrentPatientAsync(ct);
        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var appointment = await _appointments.GetByIdAsync(id, c)
                    ?? throw new NotFoundException($"Solicitud {id} no encontrada.");
                if (appointment.PatientId != patient.Id)
                    throw new NotFoundException($"Solicitud {id} no encontrada.");

                if (appointment.Status != AppointmentStatus.Pending)
                    throw new ConflictException("Solo podés cancelar solicitudes pendientes.");

                var now = _timeProvider.GetUtcNow().UtcDateTime;
                appointment.Cancel(patient.UserId, dto.Reason, now);

                return AppointmentMapping.ToDetail(appointment);
            }, ct);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo cancelar la solicitud por concurrencia; intentá de nuevo.");
        }
    }

    private async Task<Entities.Patients.Patient> GetCurrentPatientAsync(CancellationToken ct)
    {
        if (_currentUser.UserId is null)
            throw new ForbiddenException("Usuario no autenticado.");
        return await _patients.GetByUserIdAsync(_currentUser.UserId, ct)
            ?? throw new ForbiddenException("El usuario no tiene un paciente asociado.");
    }
}
