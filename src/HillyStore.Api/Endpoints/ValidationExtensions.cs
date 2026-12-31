using FluentValidation;
using ValidationException = HillyStore.Application.Common.Exceptions.ValidationException;

namespace HillyStore.Api.Endpoints;

public static class ValidationExtensions
{
    public static async Task EnsureValidAsync<T>(this IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationException(validation.Errors);
        }
    }
}
