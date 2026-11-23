using System;
using System.Diagnostics;

namespace Init.Demo
{
    /// <summary>
    /// An implementation of <see cref="ILogger"/> for use during unit tests.
    /// </summary>
    /// <remarks>
    /// Supresses logged messages and throws an exception when a warning, error or exception is logged.
    /// </remarks>
    public sealed class TestLogger : ILogger
    {
        [DebuggerStepThrough]
        public void Log(object message, object context = null) { }

        [DebuggerStepThrough]
        public void LogWarning(object message, object context = null) => throw new($"Warning logged: {message}");

        [DebuggerStepThrough]
        public void LogError(object message, object context = null) => throw new($"Error logged: {message}");

        [DebuggerStepThrough]
        public void LogException(Exception exception, object context = null) => throw exception;
    }
}