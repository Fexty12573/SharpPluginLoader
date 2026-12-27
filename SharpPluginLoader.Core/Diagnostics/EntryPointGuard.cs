using System.Linq.Expressions;
using System.Reflection;

namespace SharpPluginLoader.Core.Diagnostics;

internal static class EntryPointGuard
{
    [ThreadStatic] private static bool _isReporting;
    [ThreadStatic] private static Exception? _lastReported;

    private static readonly MethodInfo ReportMethod = typeof(EntryPointGuard)
        .GetMethod(nameof(Report), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <summary>
    /// Logs an exception that is about to escape from managed code into native code.
    /// Each exception is only reported once per thread.
    /// </summary>
    internal static void Report(Exception e, string entryPoint)
    {
        if (_isReporting || ReferenceEquals(e, _lastReported))
            return;

        _isReporting = true;
        try
        {
            _lastReported = e;
            Log.Error(
                $"[Core] Exception escaping to native code from {entryPoint} (thread {Environment.CurrentManagedThreadId}):\n{e}"
            );
        }
        catch
        {
            // In case the logger throws
        }
        finally
        {
            _isReporting = false;
        }
    }

    /// <summary>
    /// Wraps a delegate that will be called from native code so that any exception it throws
    /// is logged before being rethrown. Marshalling attributes on the delegate type are preserved.
    /// </summary>
    internal static TFunction Wrap<TFunction>(TFunction function, string entryPoint)
    {
        if (function is not Delegate del)
            return function;

        try
        {
            var invoke = typeof(TFunction).GetMethod("Invoke")!;
            var parameters = invoke.GetParameters()
                .Select(p => Expression.Parameter(p.ParameterType, p.Name))
                .ToArray();

            var returnType = invoke.ReturnType;
            var exception = Expression.Variable(typeof(Exception), "e");

            var call = Expression.Call(Expression.Constant(del, typeof(TFunction)), invoke, parameters);
            var handler = Expression.Catch(
                exception,
                Expression.Block(
                    returnType,
                    Expression.Call(ReportMethod, exception, Expression.Constant(entryPoint)),
                    Expression.Rethrow(returnType)
                )
            );

            var body = Expression.TryCatch(call, handler);
            return Expression.Lambda<TFunction>(body, parameters).Compile();
        }
        catch (Exception e)
        {
            // If the wrapper fails then just return the unwrapped delegate
            Log.Warn($"[Core] Failed to wrap {entryPoint} for exception logging: {e.GetType().Name}: {e.Message}");
            return function;
        }
    }
}
