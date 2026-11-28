// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

namespace Infinity.Echo;

public interface ISerializable
{
    public void Serialize(ref EchoObject compound, SerializationContext ctx);
    public void Deserialize(EchoObject value, SerializationContext ctx);

}
