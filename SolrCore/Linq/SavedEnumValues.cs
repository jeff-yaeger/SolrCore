namespace SolrCore.Linq
{
    using System;
    using System.Collections.Concurrent;
    using System.Reflection;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Serializer;

    // System.Text.Json saves an enum as its number, unless a [JsonConverter] on the property or on the enum type saves it another way,
    // usually by name with JsonStringEnumConverter. An app's JSON context can also save every enum by name, with UseStringEnumConverter.
    // A search has to send the value the way it was saved, so it asks the converter, or the context, to write it.
    // Without reflection only the app's JSON context can run the converter, so a serializer made with UseJsonContext has its own instance.
    internal sealed class SavedEnumValues
    {
        public static readonly SavedEnumValues WithReflection = new SavedEnumValues(typeInfoResolver: null);
        private readonly ConcurrentDictionary<MemberInfo, (Type EnumType, JsonSerializerOptions Options)?> _converters = new();
        private readonly IJsonTypeInfoResolver? _typeInfoResolver;

        public SavedEnumValues(IJsonTypeInfoResolver? typeInfoResolver)
        {
            _typeInfoResolver = typeInfoResolver;
        }

        // A string converter writes a value the enum doesn't define as a number, so this asks about a defined one.
        public bool IsSavedAsText(MemberInfo member)
        {
            var converter = GetConverter(member);
            if (!converter.HasValue)
            {
                return false;
            }

            var definedValues = Enum.GetValuesAsUnderlyingType(converter.Value.EnumType);
            return definedValues.Length > 0 && ToSavedValue(converter.Value, Enum.ToObject(converter.Value.EnumType, definedValues.GetValue(0)!)) is string;
        }

        public object? ToSavedValue(MemberInfo member, object? value)
        {
            var converter = GetConverter(member);
            return value == null || !converter.HasValue || !IsWholeNumber(value) ? value : ToSavedValue(converter.Value, Enum.ToObject(converter.Value.EnumType, value));
        }

        private static object? ToSavedValue((Type EnumType, JsonSerializerOptions Options) converter, object enumValue)
        {
            if (!converter.Options.TryGetTypeInfo(converter.EnumType, out var typeInfo))
            {
                throw SolrSerializer.CreateMissingTypeException(converter.EnumType);
            }

            using var saved = JsonSerializer.SerializeToDocument(enumValue, typeInfo);
            return saved.RootElement.ValueKind == JsonValueKind.String ? saved.RootElement.GetString() : ExpressionValues.ToSolrValue(enumValue);
        }

        // An enum comparison reaches the expression tree as its number, so the value can be an enum or any whole number type.
        private static bool IsWholeNumber(object value)
        {
            return value is Enum or sbyte or byte or short or ushort or int or uint or long or ulong;
        }

        // Only a context that knows the enum can say how it saves it. Without it, the document can't be read either, so the number is as good as anything.
        private static (Type EnumType, JsonSerializerOptions Options)? FindContextConverter(Type enumType, IJsonTypeInfoResolver typeInfoResolver)
        {
            var options = new JsonSerializerOptions { TypeInfoResolver = typeInfoResolver };
            return options.TryGetTypeInfo(enumType, out _) ? (enumType, options) : null;
        }

        private (Type EnumType, JsonSerializerOptions Options)? GetConverter(MemberInfo member)
        {
            return _converters.GetOrAdd(member, FindConverter);
        }

        private (Type EnumType, JsonSerializerOptions Options)? FindConverter(MemberInfo member)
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
            if (converter != null)
            {
                var options = new JsonSerializerOptions
                {
                    Converters = { converter },
                    TypeInfoResolver = _typeInfoResolver ?? SolrSerializer.CreateReflectionResolver()
                };
                return (enumType, options);
            }

            return enumType.IsEnum && _typeInfoResolver != null ? FindContextConverter(enumType, _typeInfoResolver) : null;
        }
    }
}
