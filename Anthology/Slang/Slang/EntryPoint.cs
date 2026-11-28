// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Slang.Native;


namespace Infinity.Slang;


/// <summary>
/// An entrypoint defined in a shader module.
/// </summary>
public unsafe class EntryPoint : ComponentType
{
    internal IEntryPoint _entryPoint;


    internal EntryPoint(IEntryPoint entryPoint, Session session) : base(entryPoint, session)
    {
        _entryPoint = entryPoint;
    }


    /// <summary>
    /// Gets the reflection information for the entrypoint function.
    /// </summary>
    public FunctionReflection GetFunctionReflection()
    {
        return new FunctionReflection(_entryPoint.GetFunctionReflection(), this);
    }
}
