using System.Linq.Expressions;
using System.Reflection;

namespace FileForge.Mediator.Behaviors;

/// <summary>
/// Inspeciona <c>Result</c> e <c>Result&lt;T&gt;</c> sem acoplar o Mediator ao SharedKernel,
/// compilando o acesso às propriedades uma única vez por <typeparamref name="TResponse"/>.
/// </summary>
internal static class ResultInspector<TResponse>
{
    public static readonly Func<TResponse, (bool IsResult, bool IsSuccess, string? ErrorCode)> Inspect = Build();

    private static Func<TResponse, (bool IsResult, bool IsSuccess, string? ErrorCode)> Build()
    {
        var responseType = typeof(TResponse);
        var isSuccessProp = responseType.GetProperty("IsSuccess", BindingFlags.Public | BindingFlags.Instance);
        var errorProp = responseType.GetProperty("Error", BindingFlags.Public | BindingFlags.Instance);

        if (isSuccessProp?.PropertyType != typeof(bool) || errorProp is null)
            return static _ => (false, true, null);

        var codeProp = errorProp.PropertyType.GetProperty("Code", BindingFlags.Public | BindingFlags.Instance);
        if (codeProp?.PropertyType != typeof(string))
            return static _ => (false, true, null);

        var param = Expression.Parameter(responseType, "response");
        var isSuccessAccess = Expression.Property(param, isSuccessProp);
        var errorAccess = Expression.Property(param, errorProp);
        var codeAccess = Expression.Property(errorAccess, codeProp);

        var tupleCtor = typeof(ValueTuple<bool, bool, string?>)
            .GetConstructor([typeof(bool), typeof(bool), typeof(string)])!;

        var newTuple = Expression.New(tupleCtor, Expression.Constant(true), isSuccessAccess, codeAccess);
        return Expression.Lambda<Func<TResponse, (bool, bool, string?)>>(newTuple, param).Compile();
    }
}
