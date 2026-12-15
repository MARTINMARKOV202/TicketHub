using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace TicketHub.Web.Infrastructure;

/// <summary>Стандартните съобщения при грешно попълнени полета – на български.</summary>
public static class BulgarianModelBindingMessages
{
    public static void Apply(DefaultModelBindingMessageProvider p)
    {
        p.SetAttemptedValueIsInvalidAccessor((value, field) => $"Стойността „{value}“ не е валидна за полето „{field}“.");
        p.SetMissingBindRequiredValueAccessor(field => $"Полето „{field}“ е задължително.");
        p.SetMissingKeyOrValueAccessor(() => "Стойността е задължителна.");
        p.SetMissingRequestBodyRequiredValueAccessor(() => "Липсват данни в заявката.");
        p.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"Стойността „{value}“ не е валидна.");
        p.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Стойността не е валидна.");
        p.SetNonPropertyValueMustBeANumberAccessor(() => "Стойността трябва да е число.");
        p.SetUnknownValueIsInvalidAccessor(field => $"Стойността за „{field}“ не е валидна.");
        p.SetValueIsInvalidAccessor(value => $"Стойността „{value}“ не е валидна.");
        p.SetValueMustBeANumberAccessor(field => $"Полето „{field}“ трябва да е число.");
        p.SetValueMustNotBeNullAccessor(field => $"Полето „{field}“ е задължително.");
    }
}
