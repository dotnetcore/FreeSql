using System;

namespace FreeSql.IoTDB
{
    public enum IoTDBColumnRole
    {
        Tag,
        Attribute,
        Field
    }

    [AttributeUsage(AttributeTargets.Property)]
    public sealed class IoTDBColumnAttribute : Attribute
    {
        public IoTDBColumnAttribute(IoTDBColumnRole role) => Role = role;

        public IoTDBColumnRole Role { get; }
    }
}
