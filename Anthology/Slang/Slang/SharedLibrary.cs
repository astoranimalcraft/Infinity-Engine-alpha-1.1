// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

using Infinity.Slang.Native;


namespace Infinity.Slang;


internal class SharedLibrary
{
    internal ISlangSharedLibrary _library;


    internal SharedLibrary(ISlangSharedLibrary library)
    {
        _library = library;
    }
}
