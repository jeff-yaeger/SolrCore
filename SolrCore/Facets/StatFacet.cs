namespace SolrCore.Facets
{
    using System;
    using System.Text.Json;
    using QueryBuilder;

    /// <summary>Works out one number over the matching documents, such as the lowest price. Read it with <see cref="FacetResults.GetStat(string)"/>.</summary>
    public sealed class StatFacet : Facet
    {
        internal const string ValueCountSuffix = ".valueCount";

        private readonly string _fieldName;
        private readonly FacetStatistic _statistic;

        /// <summary>Creates the stat. It can't have sub-facets.</summary>
        /// <param name="name">The name the result comes back under.</param>
        /// <param name="statistic">What to work out.</param>
        /// <param name="fieldName">The property name, or the Solr field name.</param>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="statistic"/> isn't a <see cref="FacetStatistic"/> value.</exception>
        public StatFacet(string name, FacetStatistic statistic, string fieldName)
            : base(name)
        {
            ArgumentException.ThrowIfNullOrEmpty(fieldName);
            if (!Enum.IsDefined(statistic))
            {
                throw new ArgumentOutOfRangeException(nameof(statistic), statistic, "Pick one of the FacetStatistic values.");
            }

            _fieldName = fieldName;
            _statistic = statistic;
        }

        internal override void Write(Utf8JsonWriter writer, Builder builder)
        {
            if (SubFacets.Count > 0)
            {
                throw new InvalidOperationException($"The stat {Name} has SubFacets, but a stat is a single number. Put the stat inside another facet's SubFacets instead.");
            }

            var fieldName = GetFieldName(_fieldName, builder);
            if (ExcludeTag == null)
            {
                WriteStat(writer, fieldName);
                return;
            }

            // Solr ignores excludeTags on a stat itself, so the stat goes inside a query facet over every match, which can leave the tagged filter out.
            writer.WriteStartObject(Name);
            writer.WriteString("type", "query");
            writer.WriteString("q", "*:*");
            writer.WriteStartObject("domain");
            writer.WriteString("excludeTags", ExcludeTag);
            writer.WriteEndObject();
            writer.WriteStartObject("facet");
            WriteStat(writer, fieldName);
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        // Solr averages no values as 0, but C# gives null, so an average also counts its values and FacetResults returns null when there were none.
        private void WriteStat(Utf8JsonWriter writer, string fieldName)
        {
            writer.WriteString(Name, $"{GetFunctionName()}({fieldName})");
            if (_statistic == FacetStatistic.Average)
            {
                writer.WriteString(Name + ValueCountSuffix, $"countvals({fieldName})");
            }
        }

        private string GetFunctionName()
        {
            return _statistic switch
            {
                FacetStatistic.Minimum => "min",
                FacetStatistic.Maximum => "max",
                FacetStatistic.Average => "avg",
                FacetStatistic.Sum => "sum",
                _ => "unique"
            };
        }
    }
}
