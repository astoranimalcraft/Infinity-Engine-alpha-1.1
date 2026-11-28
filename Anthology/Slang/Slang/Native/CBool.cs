// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using System.Runtime.InteropServices;


namespace Infinity.Slang.Native;


[StructLayout(LayoutKind.Sequential)]
internal struct CBool
{
    private byte _value;

    public static implicit operator bool(CBool cbool) => cbool._value == 1;

    public static implicit operator CBool(bool nbool) => new() { _value = (byte)(nbool ? 1 : 0) };
}
