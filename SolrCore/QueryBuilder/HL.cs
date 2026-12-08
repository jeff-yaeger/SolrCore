namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Highlighting;

    public class HL : Query, IParameterGroup
    {
        private readonly HighlightField[] _fields;

        public HL(params HighlightField[] fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            if (fields.Length == 0)
            {
                throw new ArgumentException("Pick at least one field to highlight.", nameof(fields));
            }

            _fields = fields;
        }

        public override string Render(Builder dto)
        {
            return string.Join("&", GetParameters(dto).Select(parameter => ((Query)parameter).Render(dto)));
        }

        public override void Build(Builder dto)
        {
            dto.Sb.Append(Render(dto));
        }

        IEnumerable<IBuilder> IParameterGroup.GetParameters(Builder builder)
        {
            return GetParameters(builder);
        }

        private IEnumerable<IBuilder> GetParameters(Builder dto)
        {
            var fieldNames = _fields.Select(field => GetFieldName(field.FieldName, dto.Translations)).ToArray();
            yield return new Parameter("hl", "true");
            yield return new Parameter("hl.method", "unified");

            // Without this, Solr 9 highlights nothing when the search also matches another field, like (tag_s:x AND description_t:red).
            yield return new Parameter("hl.requireFieldMatch", "true");

            // Solr 9 treats the size as a minimum and merges short sentences into one snippet, so asking for two snippets could still return one.
            yield return new Parameter("hl.fragsizeIsMinimum", "false");

            // Snippets usually end up in a web page, so Solr escapes the document text and only the <em> around each match is HTML.
            yield return new Parameter("hl.encoder", "html");
            yield return new Parameter("hl.fl", string.Join(",", fieldNames));
            for (var i = 0; i < _fields.Length; i++)
            {
                yield return new Parameter($"f.{fieldNames[i]}.hl.snippets", _fields[i].Snippets.ToString(CultureInfo.InvariantCulture));
                yield return new Parameter($"f.{fieldNames[i]}.hl.fragsize", _fields[i].FragmentSize.ToString(CultureInfo.InvariantCulture));
            }
        }
    }
}
