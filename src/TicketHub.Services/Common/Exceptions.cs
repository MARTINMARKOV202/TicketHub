namespace TicketHub.Services.Common;

/// <summary>Търсеният обект не съществува (или потребителят няма право да знае, че съществува).</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

/// <summary>Потребителят няма право да извърши действието.</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}

/// <summary>Нарушено бизнес правило – съобщението е подходящо за показване на потребителя.</summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}
