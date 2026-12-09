namespace SolrCore.Serializer
{
    using System;
    using System.Buffers;
    using System.Collections;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Text;
    using System.Text.Encodings.Web;
    using System.Text.Json;
    using System.Text.Json.Serialization;
    using System.Text.Json.Serialization.Metadata;
    using Linq;
    using Models;

    /// <summary>
    /// The default <see cref="ISolrSerializer"/>, built on System.Text.Json. It uses <see cref="Models.SolrFieldNameAttribute"/> names, leaves out null values,
    /// writes dates the way Solr reads them, and reads property names without regard to case.
    /// NaN and infinity are written and read as the strings Solr uses, such as <c>"NaN"</c>.
    /// </summary>
    public class SolrSerializer : ISolrSerializer
    {
        private readonly JsonSerializerOptions _options;

        /// <summary>Creates a serializer that finds the properties of each type through reflection.</summary>
        public SolrSerializer()
        {
            _options = CreateOptions(CreateReflectionResolver());
            SavedEnumValues = SavedEnumValues.WithReflection;
        }

#if NET9_0_OR_GREATER
        /// <summary>
        /// Creates a serializer that reads and writes only the types <paramref name="typeInfoResolver"/> knows, without reflection, for apps published with Native AOT.
        /// Use <see cref="SolrCoreBuilder.UseJsonContext(IJsonTypeInfoResolver)"/> rather than calling this yourself.
        /// </summary>
        /// <param name="typeInfoResolver">The app's <see cref="JsonSerializerContext"/>, which lists the response type of each document, like <c>[JsonSerializable(typeof(SolrResponse&lt;Item&gt;))]</c>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="typeInfoResolver"/> is null.</exception>
        public SolrSerializer(IJsonTypeInfoResolver typeInfoResolver)
        {
            ArgumentNullException.ThrowIfNull(typeInfoResolver);
            _options = CreateOptions(JsonTypeInfoResolver.Combine(typeInfoResolver, SolrCoreJsonContext.Default));
            SavedEnumValues = new SavedEnumValues(typeInfoResolver);
        }
#endif

        // LINQ searches send an enum the way its JsonConverter saves it, which without reflection only the app's JSON context can do.
        internal SavedEnumValues SavedEnumValues { get; }

        /// <inheritdoc />
        public string Serialize<TValue>(TValue value)
        {
            if (_options.TryGetTypeInfo(typeof(TValue), out var typeInfo))
            {
                return JsonSerializer.Serialize(value, (JsonTypeInfo<TValue>)typeInfo);
            }

            // A JSON context lists documents rather than the collections SolrCore writes them in, so each document is written on its own.
            if (value is IEnumerable documents && FieldPath.GetElementType(typeof(TValue)) is { } documentType)
            {
                return SerializeEach(documents, GetTypeInfo(documentType));
            }

            throw CreateMissingTypeException(typeof(TValue));
        }

        /// <inheritdoc />
        public TValue? Deserialize<TValue>(string json)
        {
            return JsonSerializer.Deserialize(json, (JsonTypeInfo<TValue>)GetTypeInfo(typeof(TValue)));
        }

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Reflection is only used when JsonSerializer.IsReflectionEnabledByDefault is true. Trimmed and Native AOT apps turn it off, and the trimmer then removes this branch.")]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Reflection is only used when JsonSerializer.IsReflectionEnabledByDefault is true. Trimmed and Native AOT apps turn it off, and the trimmer then removes this branch.")]
        internal static IJsonTypeInfoResolver CreateReflectionResolver()
        {
            return JsonSerializer.IsReflectionEnabledByDefault ? new DefaultJsonTypeInfoResolver() : JsonTypeInfoResolver.Combine();
        }

        internal static NotSupportedException CreateMissingTypeException(Type type)
        {
            var typeName = GetCSharpName(type);
#if NET9_0_OR_GREATER
            return new NotSupportedException($"SolrCore can't read or write {typeName} without reflection. Call UseJsonContext with a JsonSerializerContext that has [JsonSerializable(typeof({typeName}))].");
#else
            return new NotSupportedException($"SolrCore can't read or write {typeName} without reflection. Reading and writing documents through a JsonSerializerContext, for Native AOT, needs .NET 9 or later.");
#endif
        }

        private static JsonSerializerOptions CreateOptions(IJsonTypeInfoResolver typeInfoResolver)
        {
            return new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                PropertyNameCaseInsensitive = true,
                NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
                Converters = { new SolrUpdateConverter(), new SolrDateTimeConverter(), new SolrDateOnlyConverter() },
                TypeInfoResolver = typeInfoResolver.WithAddedModifier(ChangeToSolrName).WithAddedModifier(ReadChildLists)
            };
        }

        private static string GetCSharpName(Type type)
        {
            if (type.IsArray)
            {
                return $"{GetCSharpName(type.GetElementType()!)}[]";
            }

            if (!type.IsGenericType)
            {
                return type.Name;
            }

            var name = type.Name[..type.Name.IndexOf('`')];
            return $"{name}<{string.Join(", ", type.GetGenericArguments().Select(GetCSharpName))}>";
        }

        private static void ChangeToSolrName(JsonTypeInfo typeInfo)
        {
            foreach (var propertyInfo in typeInfo.Properties)
            {
                if (propertyInfo.AttributeProvider?.GetCustomAttributes(typeof(SolrFieldNameAttribute), true).FirstOrDefault() is SolrFieldNameAttribute attribute)
                {
                    propertyInfo.Name = attribute.Name;
                }
            }
        }

        private static void ReadChildLists(JsonTypeInfo typeInfo)
        {
            foreach (var propertyInfo in typeInfo.Properties.Where(property => property.CustomConverter == null))
            {
                propertyInfo.CustomConverter = ChildListConverter.CreateFor(propertyInfo.PropertyType);
            }
        }

        private JsonTypeInfo GetTypeInfo(Type type)
        {
            return _options.TryGetTypeInfo(type, out var typeInfo) ? typeInfo : throw CreateMissingTypeException(type);
        }

        private string SerializeEach(IEnumerable documents, JsonTypeInfo documentTypeInfo)
        {
            var output = new ArrayBufferWriter<byte>();
            using var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Encoder = _options.Encoder });
            writer.WriteStartArray();
            foreach (var document in documents)
            {
                JsonSerializer.Serialize(writer, document, documentTypeInfo);
            }

            writer.WriteEndArray();
            writer.Flush();
            return Encoding.UTF8.GetString(output.WrittenSpan);
        }
    }
}
