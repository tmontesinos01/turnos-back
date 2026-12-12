using MYV.Entities.Agenda;
using MYV.Entities.Appointments;
using MYV.Repository.Repositories;
using MYV.Repository.UnitOfWork;
using MYV.Services.Agenda.Dtos;
using MYV.Services.Common;

namespace MYV.Services.Agenda;

/// <summary>Gestión de agenda del profesional (franjas semanales y bloqueos). Solo staff.</summary>
public class AgendaAdminService
{
    private readonly IUnitOfWork _uow;
    private readonly IAvailabilityRepository _availability;
    private readonly IBlockedTimeRepository _blockedTimes;
    private readonly IAppointmentRepository _appointments;
    private readonly TimeProvider _timeProvider;
    private readonly ICurrentUser _currentUser;

    public AgendaAdminService(
        IUnitOfWork uow,
        IAvailabilityRepository availability,
        IBlockedTimeRepository blockedTimes,
        IAppointmentRepository appointments,
        TimeProvider timeProvider,
        ICurrentUser currentUser)
    {
        _uow = uow;
        _availability = availability;
        _blockedTimes = blockedTimes;
        _appointments = appointments;
        _timeProvider = timeProvider;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<AvailabilityWindowDto>> GetAvailabilityAsync(CancellationToken ct = default)
        => (await _availability.ListAsync(ct)).Select(w => new AvailabilityWindowDto
        {
            DayOfWeek = w.DayOfWeek,
            StartTime = w.StartTime,
            EndTime = w.EndTime,
        }).ToList();

    /// <summary>Reemplaza todas las franjas en una sola transacción. No altera turnos ya aprobados.</summary>
    public async Task<IReadOnlyList<AvailabilityWindowDto>> UpdateAvailabilityAsync(UpdateAvailabilityRequestDto dto, CancellationToken ct = default)
    {
        foreach (var w in dto.Windows)
        {
            if (w.EndTime <= w.StartTime)
                throw new BusinessRuleException($"La franja de {w.DayOfWeek} tiene EndTime <= StartTime.");
        }
        var byDay = dto.Windows.GroupBy(w => w.DayOfWeek);
        foreach (var group in byDay)
        {
            var ordered = group.OrderBy(w => w.StartTime).ToList();
            for (var i = 1; i < ordered.Count; i++)
                if (ordered[i].StartTime < ordered[i - 1].EndTime)
                    throw new BusinessRuleException($"Las franjas de {group.Key} se solapan.");
        }

        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var existing = await _availability.ListAsync(c);
                _availability.RemoveAll(existing);
                var items = dto.Windows.Select(w => new ProfessionalAvailability
                {
                    Id = Guid.NewGuid(),
                    DayOfWeek = w.DayOfWeek,
                    StartTime = w.StartTime,
                    EndTime = w.EndTime,
                    IsActive = true,
                }).ToList();
                _availability.AddRange(items);
                return items.Select(w => new AvailabilityWindowDto
                {
                    DayOfWeek = w.DayOfWeek,
                    StartTime = w.StartTime,
                    EndTime = w.EndTime,
                }).ToList();
            }, ct);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo actualizar la agenda por concurrencia; intentá de nuevo.");
        }
    }

    public async Task<IReadOnlyList<BlockedTimeResponseDto>> ListBlockedTimesAsync(CancellationToken ct = default)
        => (await _blockedTimes.ListFromAsync(_timeProvider.GetUtcNow().UtcDateTime, ct))
            .Select(Map).ToList();

    public async Task<BlockedTimeResponseDto> CreateBlockedTimeAsync(CreateBlockedTimeRequestDto dto, CancellationToken ct = default)
    {
        var startUtc = dto.StartAt.UtcDateTime;
        var endUtc = dto.EndAt.UtcDateTime;
        if (endUtc <= startUtc)
            throw new BusinessRuleException("EndAt debe ser posterior a StartAt.");
        if (startUtc < _timeProvider.GetUtcNow().UtcDateTime)
            throw new BusinessRuleException("No se puede crear un bloqueo en el pasado.");

        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var overlapping = await _appointments.ListOverlappingAsync(startUtc, endUtc,
                    new[] { AppointmentStatus.Approved }, ct: c);
                if (overlapping.Count > 0)
                    throw new ConflictException(
                        "El bloqueo se solapa con turnos aprobados.",
                        overlapping.Select(a => new { appointmentId = a.Id, a.StartAt, a.EndAt }));

                var blocked = new ProfessionalBlockedTime
                {
                    Id = Guid.NewGuid(),
                    StartAt = startUtc,
                    EndAt = endUtc,
                    Reason = dto.Reason,
                    CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
                    CreatedByUserId = _currentUser.UserId,
                };
                _blockedTimes.Add(blocked);
                return Map(blocked);
            }, ct);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo crear el bloqueo por concurrencia; intentá de nuevo.");
        }
    }

    public async Task DeleteBlockedTimeAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await _uow.ExecuteSerializableAsync(async c =>
            {
                var blocked = await _blockedTimes.GetByIdAsync(id, c)
                    ?? throw new NotFoundException($"Bloqueo {id} no encontrado.");
                _blockedTimes.Remove(blocked);
            }, ct);
        }
        catch (SerializationRetryExhaustedException)
        {
            throw new ConflictException("No se pudo eliminar el bloqueo por concurrencia; intentá de nuevo.");
        }
    }

    private static BlockedTimeResponseDto Map(ProfessionalBlockedTime b) => new()
    {
        Id = b.Id,
        StartAt = new DateTimeOffset(DateTime.SpecifyKind(b.StartAt, DateTimeKind.Utc)),
        EndAt = new DateTimeOffset(DateTime.SpecifyKind(b.EndAt, DateTimeKind.Utc)),
        Reason = b.Reason,
    };
}
