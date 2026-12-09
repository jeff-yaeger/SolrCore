#if NET9_0_OR_GREATER
namespace SolrCore.Serializer
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Models;

    // SolrCore's own types for writes, and the values an atomic update or a delete can hold, so an app's JSON context only has to list its own types.
    [JsonSerializable(typeof(Delete))]
    [JsonSerializable(typeof(DeleteQuery))]
    [JsonSerializable(typeof(Add))]
    [JsonSerializable(typeof(AddDistinct))]
    [JsonSerializable(typeof(Increment))]
    [JsonSerializable(typeof(Remove))]
    [JsonSerializable(typeof(Set))]
    [JsonSerializable(typeof(Dictionary<string, object>))]
    [JsonSerializable(typeof(object[]))]
    [JsonSerializable(typeof(bool))]
    [JsonSerializable(typeof(bool[]))]
    [JsonSerializable(typeof(List<bool>))]
    [JsonSerializable(typeof(DateOnly))]
    [JsonSerializable(typeof(DateOnly[]))]
    [JsonSerializable(typeof(List<DateOnly>))]
    [JsonSerializable(typeof(DateTime))]
    [JsonSerializable(typeof(DateTime[]))]
    [JsonSerializable(typeof(List<DateTime>))]
    [JsonSerializable(typeof(DateTimeOffset))]
    [JsonSerializable(typeof(DateTimeOffset[]))]
    [JsonSerializable(typeof(List<DateTimeOffset>))]
    [JsonSerializable(typeof(decimal))]
    [JsonSerializable(typeof(decimal[]))]
    [JsonSerializable(typeof(List<decimal>))]
    [JsonSerializable(typeof(double))]
    [JsonSerializable(typeof(double[]))]
    [JsonSerializable(typeof(List<double>))]
    [JsonSerializable(typeof(float))]
    [JsonSerializable(typeof(float[]))]
    [JsonSerializable(typeof(List<float>))]
    [JsonSerializable(typeof(Guid))]
    [JsonSerializable(typeof(Guid[]))]
    [JsonSerializable(typeof(List<Guid>))]
    [JsonSerializable(typeof(int))]
    [JsonSerializable(typeof(int[]))]
    [JsonSerializable(typeof(List<int>))]
    [JsonSerializable(typeof(long))]
    [JsonSerializable(typeof(long[]))]
    [JsonSerializable(typeof(List<long>))]
    [JsonSerializable(typeof(string))]
    [JsonSerializable(typeof(string[]))]
    [JsonSerializable(typeof(List<string>))]
    internal partial class SolrCoreJsonContext : JsonSerializerContext
    {
    }
}
#endif
