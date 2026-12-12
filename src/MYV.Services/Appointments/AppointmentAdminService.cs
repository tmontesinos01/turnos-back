using MYV.Entities;
using MYV.Entities.Appointments;
using MYV.Repository.Repositories;
using MYV.Repository.UnitOfWork;
using MYV.Services.Appointments.Dtos;
using MYV.Services.Availability;
using MYV.Services.Common;

namespace MYV.Services.Appointments;

/// <summary>Operaciones de staff (Admin/Reception) sobre solicitudes y turnos.</summary>
public class AppointmentAdminService
{
    private readonly IUnitOfWork _uow;
    private readonly IAppointmentRepository _appointments;
    private readonly IBlockedTimeRepository _blockedTimes;
    private readonly IAvailabilityRepository _availability;
    private readonly ITimeZoneService _timeZone;
    private readonly TimeProvider _timeProvider;
    private readonly ICurrentUser _currentUser;

    public AppointmentAdminService(
        IUnitOfWork uow,
        IAppointmentRepository appointments,
        IBlockedTimeRepository blockedTimes,
        IAvailabilityRepository availability,
        ITimeZoneService timeZone,
        TimeProvider timeProvider,
        ICurrentUser currentUser)
    {
        _uow = uow;
        _appointments = appointments;
        _blockedTimes = blockedTimes;
        _availability = availability;
        _timeZone = timeZone;
        _timeProvider = timeProvider;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<AppointmentResponseDto>> ListRequestsAsync(
        AppointmentStatus? status, DateOnly? date, Guid? serviceId, CancellationToken ct = default)
        => (await _appointments.ListRequestsAsync(status, date, serviceId, _timeZone.TimeZone, ct))
            .Select(AppointmentMapping.ToResponse).ToList();

    public async Task<IReadOnlyList<AppointmentResponseDto>> ListAgendaAsync(
        DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default)
        => (await _appointments.ListApprovedBetweenAsync(from.UtcDateTime, to.UtcDateTime, ct))
            .Select(AppointmentMapping.ToResponse).ToList();

    public async Task<AppointmentDetailResponseDto> ApproveAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            var result = await _uow.ExecuteSerializableAsync(async c =>
            {
                var now = _timeProvider.GetUtcNow().UtcDateTime;
                // Recargar dentro del callback: cada reintento revalida con datos frescos.
                var appointment = await _appointments.GetByIdAsync(id, c)
                    ?? throw new NotFoundException($"Solicitud {id} no encontrada.");

                if (appointment.Status != AppointmentStatus.Pending)
                    throw new ConflictException($"La solicitud está en estado {appointment.Status}; solo se pueden aprobar pendientes.");

                if (appointment.StartAt <= now)
                {
                    appointment.Expire("Start time passed without review", now);
                    return (Detail: AppointmentMapping.ToDetail(appointment), Expired: true);
                }

                // Revalidar agenda: el slot debe seguir existiendo y libre de aprobados/bloqueos.
                var localDate = _timeZone.LocalDateOf(appointment.StartAt);
                var windows = await _availability.ListActiveForDayAsync(localDate.DayOfWeek, c);
                var dayStart = _timeZone.LocalToUtc(localDate, TimeOnly.MinValue);
                var dayEnd = _timeZone.LocalToUtc(localDate.AddDays(1), TimeOnly.MinValue);
                var approved = await _appointments.ListOverlappingAsync(dayStart, dayEnd,
                    new[] { AppointmentStatus.Approved }, excludeId: appointment.Id, ct: c);
                var blocked = await _blockedTimes.ListOverlappingAsync(dayStart, dayEnd, c);

                var inWindow = windows.Any(w =>
                {
                    var wStart = _timeZone.LocalToUtc(localDate, w.StartTime);
                    var wEnd = _timeZone.LocalToUtc(localDate, w.EndTime);
                    return appointment.StartAt >= wStart && appointment.EndAt <= wEnd;
                });
                if (!inWindow)
                    throw new ConflictException("El horario ya no forma parte de la agenda del profesional.");

                var requested = new TimeWindow(appointment.StartAt, appointment.EndAt);
                var conflicts = approved
                    .Where(a => requested.Overlaps(new TimeWindow(a.StartAt, a.EndAt)))
                    .Select(a => (object)new { appointmentId = a.Id, a.StartAt, a.EndAt, type = "approved_appointment" })
                    .Concat(blocked
                        .Where(b => requested.Overlaps(new TimeWindow(b.StartAt, b.EndAt)))
                        .Select(b => (object)new { blockedTimeId = b.Id, b.StartAt, b.EndAt, type = "blocked_time" }))
                    .ToList();
                if (conflicts.Count > 0)
                    throw new ConflictException("El horario se solapa con un turno aprobado o un bloqueo.", conflicts);

                appointment.Approve(CurrentUserId(), now);
                return (Detail: AppointmentMapping.ToDetail(appointment), Expired: false);
            }, ct);
            if (result.Expired)
                throw new ConflictException("La solicitud venció porque su horario ya pasó; se marcó como Expired.");
            return result.Detail;
        }
        catch (DomainException ex)
        {
            throw new ConflictException(ex.Message);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo aprobar la solicitud por concurrencia; intentá de nuevo.");
        }
    }

    public async Task<AppointmentDetailResponseDto> RejectAsync(Guid id, RejectAppointmentRequestDto dto, CancellationToken ct = default)
    {
        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var appointment = await _appointments.GetByIdAsync(id, c)
                    ?? throw new NotFoundException($"Solicitud {id} no encontrada.");
                if (appointment.Status != AppointmentStatus.Pending)
                    throw new ConflictException($"La solicitud está en estado {appointment.Status}; solo se pueden rechazar pendientes.");
                appointment.Reject(CurrentUserId(), dto.Reason, _timeProvider.GetUtcNow().UtcDateTime);
                return AppointmentMapping.ToDetail(appointment);
            }, ct);
        }
        catch (DomainException ex)
        {
            throw new ConflictException(ex.Message);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo rechazar la solicitud por concurrencia; intentá de nuevo.");
        }
    }

    public async Task<AppointmentDetailResponseDto> CancelAsync(Guid id, CancelAppointmentRequestDto dto, CancellationToken ct = default)
    {
        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var appointment = await _appointments.GetByIdAsync(id, c)
                    ?? throw new NotFoundException($"Turno {id} no encontrado.");
                if (appointment.Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
                    throw new ConflictException($"El turno está en estado {appointment.Status}; no se puede cancelar.");
                if (appointment.StartAt <= _timeProvider.GetUtcNow().UtcDateTime)
                    throw new ConflictException("No se puede cancelar un turno cuyo horario ya pasó.");
                appointment.Cancel(CurrentUserId(), dto.Reason, _timeProvider.GetUtcNow().UtcDateTime);
                return AppointmentMapping.ToDetail(appointment);
            }, ct);
        }
        catch (DomainException ex)
        {
            throw new ConflictException(ex.Message);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo cancelar el turno por concurrencia; intentá de nuevo.");
        }
    }

    private string CurrentUserId()
        => _currentUser.UserId ?? throw new ForbiddenException("Usuario no autenticado.");
}
