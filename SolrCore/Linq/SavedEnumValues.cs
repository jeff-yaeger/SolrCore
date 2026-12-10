namespace SolrCore.Linq
{
    using System;
    using System.Collections.Concurrent;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Serialization;

    // System.Text.Json saves an enum as its number, unless a [JsonConverter] on the property or on the enum type saves it another way,
    // usually by name with JsonStringEnumConverter. A search has to send the value the way it was saved, so it asks that converter to write it.
    internal static class SavedEnumValues
    {
        private static readonly ConcurrentDictionary<MemberInfo, (Type EnumType, JsonSerializerOptions Options)?> Converters = new();

        // A string converter writes a value the enum doesn't define as a number, so this asks about a defined one.
        public static bool IsSavedAsText(MemberInfo member)
        {
            var converter = GetConverter(member);
            if (!converter.HasValue)
            {
                return false;
            }

            var definedValues = Enum.GetValues(converter.Value.EnumType);
            return definedValues.Length > 0 && ToSavedValue(converter.Value, definedValues.GetValue(0)!) is string;
        }

        public static object? ToSavedValue(MemberInfo member, object? value)
        {
            var converter = GetConverter(member);
            return value == null || !converter.HasValue || !IsWholeNumber(value) ? value : ToSavedValue(converter.Value, Enum.ToObject(converter.Value.EnumType, value));
        }

        private static object? ToSavedValue((Type EnumType, JsonSerializerOptions Options) converter, object enumValue)
        {
            using var saved = JsonSerializer.SerializeToDocument(enumValue, converter.EnumType, converter.Options);
            return saved.RootElement.ValueKind == JsonValueKind.String ? saved.RootElement.GetString() : ExpressionValues.ToSolrValue(enumValue);
        }

        // An enum comparison reaches the expression tree as its number, so the value can be an enum or any whole number type.
        private static bool IsWholeNumber(object value)
        {
            return value is Enum or sbyte or byte or short or ushort or int or uint or long or ulong;
        }

        private static (Type EnumType, JsonSerializerOptions Options)? GetConverter(MemberInfo member)
        {
            return Converters.GetOrAdd(member, FindConverter);
        }

        private static (Type EnumType, JsonSerializerOptions Options)? FindConverter(MemberInfo member)
        {
            var memberType = member switch
            {
                PropertyInfo property => property.PropertyType,
                FieldInfo field => field.FieldType,
                _ => null
            };
            if (memberType == null)
            {
                return null;
            }

            var enumType = Nullable.GetUnderlyingType(memberType) ?? memberType;
            var attribute = enumType.IsEnum ? member.GetCustomAttribute<JsonConverterAttribute>(inherit: true) : null;
            if (!enumType.IsEnum)
            {
                enumType = FieldPath.GetElementType(memberType) is { } elementType ? Nullable.GetUnderlyingType(elementType) ?? elementType : enumType;
            }

            attribute ??= enumType.IsEnum ? enumType.GetCustomAttribute<JsonConverterAttribute>() : null;
            var converter = attribute == null
                ? null
                : attribute.ConverterType != null ? Activator.CreateInstance(attribute.ConverterType) as JsonConverter : attribute.CreateConverter(enumType);
            return converter == null ? null : (enumType, new JsonSerializerOptions { Converters = { converter } });
        }
    }
}
