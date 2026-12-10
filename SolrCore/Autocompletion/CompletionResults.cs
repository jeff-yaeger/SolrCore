namespace SolrCore.Autocompletion
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Serializer;

    /// <summary>
    /// The values that complete what the user typed, when the search asked for them with an <see cref="QueryBuilder.Autocomplete"/>. Values that start with the text
    /// come first, then values where a later word starts with it, each most common first. Each of the two parts has at most the count you asked for.
    /// </summary>
    [JsonConverter(typeof(CompletionResultsConverter))]
    public sealed class CompletionResults : IReadOnlyList<Completion>
    {
        private readonly IReadOnlyList<Completion> _completions;

        /// <summary>Creates empty results.</summary>
        public CompletionResults()
            : this(Array.Empty<Completion>())
        {
        }

        internal CompletionResults(IReadOnlyList<Completion> completions)
        {
            _completions = completions;
        }

        /// <summary>How many values there are.</summary>
        public int Count
        {
            get
            {
                return _completions.Count;
            }
        }

        /// <summary>Gets a value by its place in the list.</summary>
        /// <param name="index">The place, from 0.</param>
        /// <returns>The value.</returns>
        public Completion this[int index]
        {
            get
            {
                return _completions[index];
            }
        }

        /// <inheritdoc />
        public IEnumerator<Completion> GetEnumerator()
        {
            return _completions.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
