// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System;

using Xunit;

namespace Infinity.Runtime.Test;

public class DebugLoggingTests
{
    [Fact]
    public void Log_WithThrowingSubscriber_DoesNotThrow()
    {
        static void ThrowingSubscriber(LogEvent _) => throw new InvalidOperationException("subscriber failed");

        Debug.OnLog += ThrowingSubscriber;
        try
        {
            Debug.Log("A broken log subscriber must not break the caller.");
        }
        finally
        {
            Debug.OnLog -= ThrowingSubscriber;
        }
    }
}
