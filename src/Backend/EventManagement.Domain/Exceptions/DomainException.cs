namespace EventManagement.Domain.Exceptions;

/// <summary>
/// Raised when a business invariant of the domain model would be violated
/// (e.g. publishing an event in the past, reducing capacity below confirmed seats).
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message)
    {
    }
}
