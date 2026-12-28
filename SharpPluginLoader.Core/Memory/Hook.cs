using Reloaded.Hooks;
using Reloaded.Hooks.Definitions;
using SharpPluginLoader.Core.Diagnostics;

namespace SharpPluginLoader.Core.Memory
{
    /// <summary>
    /// Used to mark a method as a hook.
    /// </summary>
    /// <remarks>
    /// Methods marked with this attribute must be in a class marked with <see cref="HookProviderAttribute"/>.
    /// Additionally, the method must be static <b>unless</b> it is inside an <see cref="IPlugin"/> class.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method)]
    public class HookAttribute : Attribute
    {
        public long Address { get; init; }
        public string? Pattern { get; init; }
        public int Offset { get; init; }
        public bool Cache { get; init; }
    }

    /// <summary>
    /// Used to mark a class as a hook provider. Classes marked with this attribute are allowed
    /// to contain methods marked with <see cref="HookAttribute"/>. All hooks in the class will be
    /// automatically registered when the plugin is loaded, and unregistered when the plugin is unloaded.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class HookProviderAttribute : Attribute;

    public static class Hook
    {
        /// <summary>
        /// Creates a new native function hook.
        /// </summary>
        /// <typeparam name="TFunction">The type of the function to hook</typeparam>
        /// <param name="address">The address of the function to hook</param>
        /// <param name="hook">The hook function</param>
        /// <returns>The hook object</returns>
        public static Hook<TFunction> Create<TFunction>(long address, TFunction hook)
        {
            return new Hook<TFunction>(hook, address);
        }

        /// <summary>
        /// Creates a new native function hook.
        /// </summary>
        /// <typeparam name="TFunction">The type of the function to hook</typeparam>
        /// <param name="pattern">A pattern to scan for to find the address of the function to hook</param>
        /// <param name="offset">An offset from the scanned for address to the start of the function</param>
        /// <param name="hook">The hook function</param>
        /// <returns>The hook object, if the scan returned a result</returns>
        public static Hook<TFunction>? Create<TFunction>(string pattern, int offset, TFunction hook)
        {
            var addr = PatternScanner.FindFirst(Pattern.FromString(pattern));
            if (addr == 0)
                return null;

            return Create(addr + offset, hook);
        }

        /// <inheritdoc cref="Hook.Create{TFunction}(long, TFunction)"/>
        /// <remarks>
        /// This function creates the hook <i>without</i> exception logging. The overhead introduced
        /// by exception logging is negligible so you should only use this function for hooks
        /// that get called thousands of times per frame.
        /// </remarks>
        public static Hook<TFunction> CreateUnwrapped<TFunction>(long address, TFunction hook)
        {
            return new Hook<TFunction>(hook, address, false);
        }

        /// <inheritdoc cref="Hook.Create{TFunction}(string, int, TFunction)"/>
        /// <remarks>
        /// This function creates the hook <i>without</i> exception logging. The overhead introduced
        /// by exception logging is negligible so you should only use this function for hooks
        /// that get called thousands of times per frame.
        /// </remarks>
        public static Hook<TFunction>? CreateUnwrapped<TFunction>(string pattern, int offset, TFunction hook)
        {
            var addr = PatternScanner.FindFirst(Pattern.FromString(pattern));
            if (addr == 0)
                return null;

            return CreateUnwrapped(addr + offset, hook);
        }

        internal static object CreateHookLock = new();
    }

    /// <summary>
    /// Represents a native function hook.
    /// </summary>
    /// <typeparam name="TFunction">The type of the hooked function</typeparam>
    /// <remarks>
    /// Use <see cref="Hook.Create{TFunction}(long, TFunction)"/> to create a new hook.
    /// </remarks>
    public class Hook<TFunction> : IDisposable
    {
        /// <summary>
        /// Enables the hook.
        /// </summary>
        public void Enable() => _hook.Enable();

        /// <summary>
        /// Disables the hook.
        /// </summary>
        public void Disable() => _hook.Disable();

        /// <summary>
        /// Gets the original function.
        /// </summary>
        public TFunction Original => _hook.OriginalFunction;

        /// <summary>
        /// Gets a value indicating whether the hook is enabled.
        /// </summary>
        public bool IsEnabled => _hook.IsHookEnabled;

        #region Internal
        internal Hook(TFunction hook, long address, bool logExceptions = true)
        {
            lock (Hook.CreateHookLock)
            {
                if (logExceptions)
                {
                    hook = EntryPointGuard.Wrap(hook, $"Hook {typeof(TFunction).Name} @ 0x{address:X}");
                }

                _hook = ReloadedHooks.Instance.CreateHook(hook, address).Activate();
            }
        }

        public void Dispose()
        {
            if (IsEnabled)
                Disable();
        }

        private readonly IHook<TFunction> _hook;
        #endregion
    }
}
