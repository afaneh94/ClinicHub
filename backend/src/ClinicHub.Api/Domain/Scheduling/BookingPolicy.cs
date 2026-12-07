namespace ClinicHub.Api.Domain.Scheduling;

/// <summary>Clinic-wide booking constants shared by slot listing and booking.</summary>
public static class BookingPolicy
{
    /// <summary>How far ahead patients may look for (and book) slots.</summary>
    public const int HorizonDays = 90;
}
