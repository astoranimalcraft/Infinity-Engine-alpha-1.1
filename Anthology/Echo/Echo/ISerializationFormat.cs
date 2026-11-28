// This file is part of the Infinity Engine
// Licensed under the MIT License. See the LICENSE file in the project root for details.

namespace Infinity.Echo;

public interface ISerializationFormat
{
    bool CanHandle(Type type);
    EchoObject Serialize(Type targetType, object value, SerializationContext context);
    object? Deserialize(EchoObject value, Type targetType, SerializationContext context);
}
