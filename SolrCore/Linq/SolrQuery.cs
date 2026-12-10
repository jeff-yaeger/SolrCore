namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Autocompletion;
    using Facets;
    using Highlighting;
    using Models;
    using Repository;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    /// <summary>
    /// A LINQ search of a repository. Start one with <c>Where</c>, <c>Search</c> or <c>Query()</c> on the repository. Each method returns a new query,
    /// and nothing is sent to Solr until a method ending in Async runs it.
    /// </summary>
    /// <typeparam name="TKey">The type of the document id.</typeparam>
    /// <typeparam name="TEntity">The document class.</typeparam>
    public sealed class SolrQuery<TKey, TEntity> where TEntity : class where TKey : IEquatable<TKey>
    {
        internal const int DefaultPageSize = 1000;
        private const string AllFields = "*";
        private const string IdField = "id";
        private const string ScoreField = "score";

        private readonly ChildDocuments[] _children;
        private readonly CollapseSettings? _collapse;
        private readonly Facet[] _facets;
        private readonly FQ[] _filters;
        private readonly HighlightField[] _highlights;
        private readonly bool _ignoreDefaultQueries;
        private readonly ISolrRepository<TKey, TEntity> _repository;
        private readonly int? _rows;
        private readonly Query[] _searches;
        private readonly SortField[] _sortFields;
        private readonly SpellCheck? _spellCheck;
        private readonly int? _start;

        internal SolrQuery(ISolrRepository<TKey, TEntity> repository)
            : this(repository, Array.Empty<FQ>(), Array.Empty<Query>(), Array.Empty<SortField>(), Array.Empty<Facet>(), Array.Empty<HighlightField>(), Array.Empty<ChildDocuments>(), spellCheck: null, collapse: null, start: null, rows: null, ignoreDefaultQueries: false)
        {
        }

        private SolrQuery(ISolrRepository<TKey, TEntity> repository, FQ[] filters, Query[] searches, SortField[] sortFields, Facet[] facets, HighlightField[] highlights, ChildDocuments[] children, SpellCheck? spellCheck, CollapseSettings? collapse, int? start, int? rows, bool ignoreDefaultQueries)
        {
            ArgumentNullException.ThrowIfNull(repository);
            _repository = repository;
            _filters = filters;
            _searches = searches;
            _sortFields = sortFields;
            _facets = facets;
            _highlights = highlights;
            _children = children;
            _spellCheck = spellCheck;
            _collapse = collapse;
            _start = start;
            _rows = rows;
            _ignoreDefaultQueries = ignoreDefaultQueries;
        }

        /// <summary>Filters the results without changing their scores. Solr caches filters, so use Where for conditions that repeat.</summary>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <param name="tag">A tag for the filter, so a facet can leave it out with its excludeTag.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public SolrQuery<TKey, TEntity> Where(Expression<Func<TEntity, bool>> predicate, string? tag = null)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var filter = PredicateTranslator.Translate(predicate, SavedEnumValues);
            return filter is AllQuery ? this : Where(filter, tag);
        }

        /// <summary>Filters the results with a SolrCore query, for syntax LINQ can't write.</summary>
        /// <param name="filter">The filter.</param>
        /// <param name="tag">A tag for the filter, so a facet can leave it out with its excludeTag.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> Where(Query filter, string? tag = null)
        {
            ArgumentNullException.ThrowIfNull(filter);
            var filterQuery = tag == null ? new FQ(filter) : new TaggedFQ(tag, filter);
            return Copy(filters: [.. _filters, filterQuery]);
        }

        /// <summary>Adds a condition to the main query, so it counts toward the relevance score. Use it for what the user typed.</summary>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public SolrQuery<TKey, TEntity> Search(Expression<Func<TEntity, bool>> predicate)
        {
            ArgumentNullException.ThrowIfNull(predicate);
            var query = PredicateTranslator.Translate(predicate, SavedEnumValues);
            return query is AllQuery ? this : Search(query);
        }

        /// <summary>Adds a SolrCore query to the main query, so it counts toward the relevance score.</summary>
        /// <param name="query">The query.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> Search(Query query)
        {
            ArgumentNullException.ThrowIfNull(query);
            return Copy(searches: [.. _searches, query]);
        }

        /// <summary>Finds the documents whose vector property is nearest to a vector.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The vector property.</param>
        /// <param name="vector">The vector to compare with.</param>
        /// <param name="topK">How many nearest documents to find.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> SearchNearest<TValue>(Expression<Func<TEntity, TValue>> field, IReadOnlyList<float> vector, int topK = 10)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Search(new Knn(FieldPath.GetFieldName(field), vector, topK));
        }

        /// <summary>
        /// Finds the documents most like one document, by the words they share in text properties. The document itself isn't returned,
        /// and the best matches come first. For more settings, pass a <see cref="MoreLikeThis"/> query to Search.
        /// </summary>
        /// <param name="id">The id of the document to compare with. Solr returns an error, thrown as <see cref="SolrException"/>, when no document has it.</param>
        /// <param name="fields">The text properties to compare, like <c>item =&gt; item.Description</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentException">There are no properties.</exception>
        public SolrQuery<TKey, TEntity> SearchSimilar(TKey id, params Expression<Func<TEntity, object?>>[] fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            return Search(new MoreLikeThis(id, fields.Select(field => FieldPath.GetFieldName(field))));
        }

        /// <summary>
        /// Returns a nested document property with each result, like <c>item =&gt; item.Parts</c>. Without it, Solr leaves nested documents out.
        /// The children come back in the order they were saved. To sort or page them, write Where, OrderBy, OrderByDescending, ThenBy, ThenByDescending, Skip and Take
        /// on the property, the way EF Core's Include works: <c>item =&gt; item.Parts.OrderBy(part =&gt; part.Price).Take(5)</c>.
        /// A sort or Skip returns at most 10,000 children for each result unless Take or <paramref name="limit"/> asks for more.
        /// Calling it again for the same property replaces the earlier call.
        /// </summary>
        /// <typeparam name="TChild">The nested document class.</typeparam>
        /// <param name="children">The property that holds the nested documents, with any Where, sort, Skip and Take.</param>
        /// <param name="filter">Which children to return, like <c>part =&gt; part.Price &lt; 20</c>. Leave it out to return them all.</param>
        /// <param name="limit">The most children to return for each result. Leave it out to return them all.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentException">The property holds values like strings or numbers, not nested documents.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> or Take isn't positive, or Skip is negative.</exception>
        /// <exception cref="NotSupportedException">Part of the filter or sort can't be turned into a Solr query, or Skip or Take comes before Where or a sort.</exception>
        public SolrQuery<TKey, TEntity> IncludeChildren<TChild>(Expression<Func<TEntity, IEnumerable<TChild>?>> children, Expression<Func<TChild, bool>>? filter = null, int? limit = null)
        {
            ArgumentNullException.ThrowIfNull(children);
            if (limit.HasValue)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit.Value, nameof(limit));
            }

            if (FieldPath.IsSingleValue(typeof(TChild)))
            {
                throw new ArgumentException($"{children} holds values, not nested documents. Solr returns those with the document already.", nameof(children));
            }

            var included = ChildDocuments.Create(children, filter, limit, SavedEnumValues);
            return Copy(children: [.. _children.Where(existing => existing.FieldName != included.FieldName), included]);
        }

        /// <summary>Sorts by a property, lowest first, replacing any earlier sort. Documents without a value come first, the way C# sorts null.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> OrderBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [SortField.Create(field, SortDirection.Asc)]);
        }

        /// <summary>Sorts by a property, highest first, replacing any earlier sort. Documents without a value come last, the way C# sorts null.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> OrderByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [SortField.Create(field, SortDirection.Desc)]);
        }

        /// <summary>Sorts documents that tie on the earlier sorts by another property, lowest first.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> ThenBy<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, SortField.Create(field, SortDirection.Asc)]);
        }

        /// <summary>Sorts documents that tie on the earlier sorts by another property, highest first.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> ThenByDescending<TValue>(Expression<Func<TEntity, TValue>> field)
        {
            ArgumentNullException.ThrowIfNull(field);
            return Copy(sortFields: [.. _sortFields, SortField.Create(field, SortDirection.Desc)]);
        }

        /// <summary>Skips the first matches.</summary>
        /// <param name="count">How many to skip.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
        public SolrQuery<TKey, TEntity> Skip(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Copy(start: count);
        }

        /// <summary>Returns at most this many matches. Without it, the repository's default rows are used.</summary>
        /// <param name="count">How many to return.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
        public SolrQuery<TKey, TEntity> Take(int count)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(count);
            return Copy(rows: count);
        }

        /// <summary>Leaves out the type's default queries, such as the soft delete check, so inactive documents are found too.</summary>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> IgnoreDefaultQueries()
        {
            return Copy(ignoreDefaultQueries: true);
        }

        /// <summary>Counts the documents for each value of a property, most common first. The results are named after the property; read them with <c>GetBuckets(item =&gt; item.Brand)</c>.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="limit">How many values to return, or <see cref="Facets.TermsFacet.AllValues"/>.</param>
        /// <param name="excludeTag">A filter tag to leave out when counting, so the other choices stay visible after one is picked.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> FacetBy<TValue>(Expression<Func<TEntity, TValue>> field, int limit = 10, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateTermsFacet(field, limit, excludeTag, subFacets, SavedEnumValues));
        }

        /// <summary>Counts the documents in ranges of a numeric property. The results are named after the property.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range.</param>
        /// <param name="excludeTag">A filter tag to leave out when counting, so the other choices stay visible after one is picked.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, double start, double end, double gap, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateRangeFacet(field, start, end, gap, excludeTag, subFacets, SavedEnumValues));
        }

        /// <summary>Counts the documents in ranges of a date property. The results are named after the property.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="start">The start of the first range.</param>
        /// <param name="end">The end of the last range.</param>
        /// <param name="gap">The size of each range in Solr date math, for example <c>+1MONTH</c>.</param>
        /// <param name="excludeTag">A filter tag to leave out when counting, so the other choices stay visible after one is picked.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> FacetByRange<TValue>(Expression<Func<TEntity, TValue>> field, DateTime start, DateTime end, string gap, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateRangeFacet(field, start, end, gap, excludeTag, subFacets, SavedEnumValues));
        }

        /// <summary>Counts the documents that match a condition. Read the count with <c>Facets.GetCount(name)</c>.</summary>
        /// <param name="name">The name the results come back under.</param>
        /// <param name="predicate">The condition, like <c>item =&gt; item.Price &lt; 20</c>.</param>
        /// <param name="excludeTag">A filter tag to leave out when counting, so the other choices stay visible after one is picked.</param>
        /// <param name="subFacets">Facets to work out inside each bucket, like <c>brand =&gt; brand.FacetStat(item =&gt; item.Price, FacetStatistic.Average)</c>.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="NotSupportedException">Part of the condition can't be turned into a Solr query.</exception>
        public SolrQuery<TKey, TEntity> FacetByQuery(string name, Expression<Func<TEntity, bool>> predicate, string? excludeTag = null, Func<FacetBuilder<TEntity>, FacetBuilder<TEntity>>? subFacets = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateQueryFacet(name, predicate, excludeTag, subFacets, SavedEnumValues));
        }

        /// <summary>Works out one number over the matches, such as the lowest price. It's named after what it works out, like <c>MinimumPrice</c>; read it with <c>GetStat</c>.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="statistic">What to work out.</param>
        /// <param name="name">A name of your own, needed for two of the same stat on one property.</param>
        /// <param name="excludeTag">A filter tag to leave out when counting, so the other choices stay visible after one is picked.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> FacetStat<TValue>(Expression<Func<TEntity, TValue>> field, FacetStatistic statistic, string? name = null, string? excludeTag = null)
        {
            return Facet(FacetBuilder<TEntity>.CreateStatFacet(field, statistic, name, excludeTag));
        }

        /// <summary>Adds a facet built with the classes in <c>SolrCore.Facets</c>.</summary>
        /// <param name="facet">The facet.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentException">Another facet has the same name.</exception>
        public SolrQuery<TKey, TEntity> Facet(Facet facet)
        {
            ArgumentNullException.ThrowIfNull(facet);
            Facets.Facet.ThrowIfNamesRepeat([.. _facets, facet], nameof(facet));
            return Copy(facets: [.. _facets, facet]);
        }

        /// <summary>Highlights matches in a property. Read the snippets with <c>GetSnippets</c>.</summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="snippets">The most snippets to return for each document.</param>
        /// <param name="fragmentSize">About how many characters each snippet has. 0 returns the whole field.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> Highlight<TValue>(Expression<Func<TEntity, TValue>> field, int snippets = 1, int fragmentSize = 100)
        {
            ArgumentNullException.ThrowIfNull(field);
            var highlight = new HighlightField(FieldPath.GetFieldName(field), snippets, fragmentSize);
            return Copy(highlights: [.. _highlights.Where(existing => existing.FieldName != highlight.FieldName), highlight]);
        }

        /// <summary>
        /// Checks the spelling of what the user typed, for a "did you mean" link. Read the results from <c>SpellCheck</c> on <see cref="ToResponseAsync"/>'s response.
        /// Solr's spellcheck component has to be added to the core's /select handler first, as the README shows. Replaces an earlier spell check.
        /// </summary>
        /// <param name="text">What the user typed, read as plain words: a minus, quotes or field:value have no special meaning. Empty text checks nothing.</param>
        /// <param name="fields">
        /// The properties the text is searched in, like <c>item =&gt; item.Name</c>. Solr runs each corrected text against them, with the query's Where filters,
        /// and only returns the corrections that find a document with every word.
        /// </param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentException">There are no properties.</exception>
        public SolrQuery<TKey, TEntity> SpellCheck(string text, params Expression<Func<TEntity, object?>>[] fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            return SpellCheck(new SpellCheck(text, fields.Select(field => FieldPath.GetFieldName(field))));
        }

        /// <summary>Checks spelling with a <see cref="SolrCore.QueryBuilder.SpellCheck"/>, to change how many corrections and suggestions come back. Replaces an earlier spell check.</summary>
        /// <param name="spellCheck">The spell check.</param>
        /// <returns>A new query. This one isn't changed.</returns>
        public SolrQuery<TKey, TEntity> SpellCheck(SpellCheck spellCheck)
        {
            ArgumentNullException.ThrowIfNull(spellCheck);
            return Copy(spellCheck: spellCheck);
        }

        /// <summary>
        /// Keeps one match for each value of a property, like one product for each model: the first one in the query's order, or the most relevant without a sort.
        /// The kept matches are ordinary results, so Skip, Take, CountAsync, AsAsyncEnumerable, facets and highlighting work on them. Calling it again replaces the earlier call.
        /// On SolrCloud, every document with the same value has to be on the same shard, or a value can be kept once on each shard.
        /// </summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.ModelId</c>. Solr collapses on a property saved as a single string, int or float.</param>
        /// <param name="missing">What to do with matches that have no value. By default each of them is kept.</param>
        /// <param name="includeCollapsed">
        /// How many of the collapsed matches to return for each kept one, in the same order. Read them with <c>GetCollapsed</c> on <see cref="ToResponseAsync"/>'s response.
        /// </param>
        /// <returns>A new query. This one isn't changed.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="includeCollapsed"/> is negative.</exception>
        public SolrQuery<TKey, TEntity> CollapseBy<TValue>(Expression<Func<TEntity, TValue>> field, CollapseMissing missing = CollapseMissing.KeepEach, int includeCollapsed = 0)
        {
            ArgumentNullException.ThrowIfNull(field);
            ArgumentOutOfRangeException.ThrowIfNegative(includeCollapsed);
            return Copy(collapse: new CollapseSettings(FieldPath.GetFieldName(field), missing, includeCollapsed));
        }

        /// <summary>
        /// Groups the matches by a property's value. Skip and Take then count groups. On SolrCloud, the group count can be too high,
        /// unless every document with the same value is on the same shard.
        /// </summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">The property, like <c>item =&gt; item.Price</c>.</param>
        /// <param name="perGroup">How many documents to return in each group.</param>
        /// <returns>A query that returns groups.</returns>
        /// <exception cref="InvalidOperationException">The query has a CollapseBy, which Solr can't do in a grouped search.</exception>
        public SolrGroupQuery<TKey, TEntity> GroupBy<TValue>(Expression<Func<TEntity, TValue>> field, int perGroup = 1)
        {
            ArgumentNullException.ThrowIfNull(field);
            if (_collapse.HasValue)
            {
                throw new InvalidOperationException("GroupBy can't be used after CollapseBy, because Solr rejects a search that both collapses and groups. Use one or the other.");
            }

            return new SolrGroupQuery<TKey, TEntity>(this, FieldPath.GetFieldName(field), perGroup);
        }

        internal ISolrRepository<TKey, TEntity> Repository
        {
            get
            {
                return _repository;
            }
        }

        private SavedEnumValues SavedEnumValues
        {
            get
            {
                return _repository is SolrRepository<TKey, TEntity> repository ? repository.SavedEnumValues : SavedEnumValues.WithReflection;
            }
        }

        internal Query GetDeleteQuery()
        {
            if (_start.HasValue || _rows.HasValue)
            {
                throw new InvalidOperationException("Skip and Take can't be used with DeleteAsync, because Solr deletes every match. Narrow the matches with Where instead.");
            }

            if (_collapse.HasValue)
            {
                throw new InvalidOperationException("CollapseBy can't be used with DeleteAsync, because Solr deletes every match, not only the kept ones. Narrow the matches with Where instead.");
            }

            var clauses = _searches.Concat(_filters.SelectMany(filter => filter.FilterQueries)).ToArray();
            if (clauses.Length == 0)
            {
                throw new InvalidOperationException("DeleteAsync needs a Where or Search, so a query can't delete every document by accident. To delete every document, use DeleteAllAsync.");
            }

            return new AndOperator(clauses);
        }

        /// <summary>Builds the search without running it, to see what's sent or to change it.</summary>
        /// <returns>The search.</returns>
        public QueryBuilder ToQueryBuilder()
        {
            return ToQueryBuilder(Array.Empty<IQuery>());
        }

        internal QueryBuilder ToQueryBuilder(params IQuery[] extraParameters)
        {
            var parameters = GetSearchAndFilters();
            if (_sortFields.Length > 0)
            {
                parameters.Add(new SortFields(_sortFields));
            }

            if (_start.HasValue)
            {
                parameters.Add(new Start(_start.Value));
            }

            if (_rows.HasValue)
            {
                parameters.Add(new Rows(_rows.Value));
            }

            if (_facets.Length > 0)
            {
                parameters.Add(new JsonFacet(_facets));
            }

            if (_highlights.Length > 0)
            {
                parameters.Add(new HL(_highlights));
            }

            if (_spellCheck != null)
            {
                parameters.Add(_spellCheck);
            }

            if (_collapse is { } collapse)
            {
                parameters.Add(new Collapse(collapse.FieldName, _sortFields, collapse.Missing, collapse.IncludeCollapsed));
            }

            parameters.AddRange(extraParameters);
            parameters.AddRange(GetChildParameters(extraParameters));
            return new QueryBuilder(parameters.ToArray());
        }

        /// <summary>Runs the search and returns everything Solr sent back, including facets and highlighting.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The response.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<SolrResponse<TEntity>> ToResponseAsync(CancellationToken cancellationToken = default)
        {
            return await GetAsync(ToQueryBuilder(), cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Runs the search and returns the documents.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The documents.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<List<TEntity>> ToListAsync(CancellationToken cancellationToken = default)
        {
            var response = await ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.Response.Docs;
        }

        /// <summary>Runs the search for one document.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The first document, or null when nothing matches.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<TEntity?> FirstOrDefaultAsync(CancellationToken cancellationToken = default)
        {
            var firstPage = await Take(1).ToListAsync(cancellationToken).ConfigureAwait(false);
            return firstPage.FirstOrDefault();
        }

        /// <summary>Counts the matches without returning any documents.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>How many documents match.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<long> CountAsync(CancellationToken cancellationToken = default)
        {
            var response = await Take(0).ToResponseAsync(cancellationToken).ConfigureAwait(false);
            return response.Response.NumFound;
        }

        /// <summary>Checks whether anything matches.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>True when at least one document matches.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<bool> AnyAsync(CancellationToken cancellationToken = default)
        {
            var count = await CountAsync(cancellationToken).ConfigureAwait(false);
            return count > 0;
        }

        /// <summary>
        /// Reads every match, a page at a time, with Solr's cursor paging. Take limits the total. The sort gets the id added, which cursor paging needs.
        /// </summary>
        /// <param name="pageSize">How many documents to ask for in each request.</param>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The documents, read as they're needed.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> isn't positive.</exception>
        /// <exception cref="InvalidOperationException">The query uses Skip, which cursor paging can't do.</exception>
        public IAsyncEnumerable<TEntity> AsAsyncEnumerable(int pageSize = DefaultPageSize, CancellationToken cancellationToken = default)
        {
            return AsAsyncEnumerable(pageSize, Array.Empty<IQuery>(), cancellationToken);
        }

        /// <summary>
        /// Finds values of a property that complete what the user typed, for a search box's dropdown, like "Bike Helmet" for "bik". Only values of the query's matches
        /// come back, so Where, Search, CollapseBy and default queries like soft deletes apply. Values that start with the text come first, then values where a later
        /// word starts with it, each most common first, ignoring case. It needs no change to Solr's config.
        /// </summary>
        /// <typeparam name="TValue">The type of the property.</typeparam>
        /// <param name="field">
        /// A string property, like <c>item =&gt; item.Name</c>, or a list of strings. With Solr's stock schema, a text property returns nothing,
        /// because Solr can't count its words, and number and date properties throw a <see cref="SolrException"/>.
        /// </param>
        /// <param name="text">What the user typed so far. Spaces before it are ignored, and empty text returns nothing without asking Solr.</param>
        /// <param name="count">The most values to return.</param>
        /// <param name="anyWord">False returns only values that start with the text.</param>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The values, each with how many matches have it.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> isn't positive.</exception>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<List<Completion>> AutocompleteAsync<TValue>(Expression<Func<TEntity, TValue>> field, string text, int count = 10, bool anyWord = true, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(field);
            var autocomplete = new Autocomplete(FieldPath.GetFieldName(field), text, count, anyWord);
            if (string.IsNullOrWhiteSpace(text))
            {
                return new List<Completion>();
            }

            var parameters = GetSearchAndFilters();
            parameters.Add(new Rows(0));
            if (_collapse is { } collapse)
            {
                parameters.Add(new Collapse(collapse.FieldName, _sortFields, collapse.Missing, includeCollapsed: 0));
            }

            parameters.Add(autocomplete);
            var response = await GetAsync(new QueryBuilder(parameters.ToArray()), cancellationToken).ConfigureAwait(false);
            return response.Completions.Take(count).ToList();
        }

        /// <summary>Returns something made from each document rather than the document. Solr is only asked for the properties the selector uses, when SolrCore can tell which they are.</summary>
        /// <typeparam name="TResult">What the selector makes.</typeparam>
        /// <param name="selector">Makes the result from a document, like <c>item =&gt; new { item.Id, item.Name }</c>.</param>
        /// <returns>A query that returns the results.</returns>
        public SolrSelectQuery<TKey, TEntity, TResult> Select<TResult>(Expression<Func<TEntity, TResult>> selector)
        {
            ArgumentNullException.ThrowIfNull(selector);
            return new SolrSelectQuery<TKey, TEntity, TResult>(this, selector.Compile(), SelectedFields.Find(selector));
        }

        /// <summary>Runs the search and returns the documents with their relevance scores.</summary>
        /// <param name="cancellationToken">Cancels the search.</param>
        /// <returns>The documents and scores.</returns>
        /// <exception cref="SolrException">Solr rejected the search.</exception>
        public async Task<List<ScoredDocument<TEntity>>> ToScoredListAsync(CancellationToken cancellationToken = default)
        {
            var query = ToQueryBuilder(CreateFieldList(AllFields, ScoreField));
            var response = await _repository.GetAsync<ScoredDocument<TEntity>>(query, _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
            return response.Response.Docs;
        }

        internal IAsyncEnumerable<TEntity> AsAsyncEnumerable(int pageSize, IQuery[] extraParameters, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
            if (_start > 0)
            {
                throw new InvalidOperationException("Skip can't be used with AsAsyncEnumerable, because Solr's cursor paging always starts at the first result. Narrow the results with Where instead.");
            }

            return ReadAllPagesAsync(pageSize, extraParameters, cancellationToken);
        }

        internal async Task<SolrResponse<TEntity>> GetAsync(QueryBuilder query, CancellationToken cancellationToken)
        {
            return await _repository.GetAsync(query, _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
        }

        private async IAsyncEnumerable<TEntity> ReadAllPagesAsync(int pageSize, IQuery[] extraParameters, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var sort = new SortFields(GetCursorSortFields());
            var remaining = _rows ?? int.MaxValue;
            var cursorMark = CursorMark.Start;
            while (remaining > 0)
            {
                var rows = Math.Min(pageSize, remaining);
                var parameters = GetSearchAndFilters();
                parameters.Add(sort);
                parameters.Add(new Rows(rows));
                parameters.Add(new CursorMark(cursorMark));
                if (_collapse is { } collapse)
                {
                    // The collapsed documents can't be read through AsAsyncEnumerable, so Solr isn't asked for them.
                    parameters.Add(new Collapse(collapse.FieldName, _sortFields, collapse.Missing, includeCollapsed: 0));
                }

                parameters.AddRange(extraParameters);
                parameters.AddRange(GetChildParameters(extraParameters));

                var response = await _repository.GetAsync(new QueryBuilder(parameters.ToArray()), _ignoreDefaultQueries, cancellationToken).ConfigureAwait(false);
                foreach (var document in response.Response.Docs)
                {
                    yield return document;
                }

                remaining -= response.Response.Docs.Count;
                var nextCursorMark = response.NextCursorMark;
                if (response.Response.Docs.Count < rows || nextCursorMark == null || nextCursorMark == cursorMark)
                {
                    yield break;
                }

                cursorMark = nextCursorMark;
            }
        }

        // A cursor resumes after the sort values of the last document, so the sort has to end on the unique id or documents with equal values would be skipped or repeated.
        private SortField[] GetCursorSortFields()
        {
            if (_sortFields.Any(field => field.FieldName == IdField))
            {
                return _sortFields;
            }

            if (_sortFields.Length == 0)
            {
                return [new SortField(ScoreField, SortDirection.Desc), new SortField(IdField, SortDirection.Asc)];
            }

            return [.. _sortFields, new SortField(IdField, SortDirection.Asc)];
        }

        private List<IQuery> GetSearchAndFilters()
        {
            var parameters = new List<IQuery>();
            if (_searches.Length > 0)
            {
                parameters.Add(new Q(_searches.Length == 1 ? _searches[0] : new AndOperator(_searches)));
            }

            parameters.AddRange(_filters);
            return parameters;
        }

        // A caller's own field list, like Select's, lists only single-value fields, so it never asks for the children.
        private IEnumerable<IQuery> GetChildParameters(IQuery[] extraParameters)
        {
            if (_children.Length == 0)
            {
                return Array.Empty<IQuery>();
            }

            var parameters = _children.SelectMany(child => child.CreateParameters()).Cast<IQuery>().ToList();
            if (!extraParameters.Any(parameter => parameter is FL))
            {
                parameters.Add(CreateFieldList(AllFields));
            }

            return parameters;
        }

        private FL CreateFieldList(params string[] fieldNames)
        {
            var transformers = _children.Select(child => (IQuery)child.CreateTransformer());
            return new FL(transformers.Prepend(new Fields(fieldNames)).ToArray());
        }

        private SolrQuery<TKey, TEntity> Copy(FQ[]? filters = null, Query[]? searches = null, SortField[]? sortFields = null, Facet[]? facets = null, HighlightField[]? highlights = null, ChildDocuments[]? children = null, SpellCheck? spellCheck = null, CollapseSettings? collapse = null, int? start = null, int? rows = null, bool? ignoreDefaultQueries = null)
        {
            return new SolrQuery<TKey, TEntity>(
                _repository,
                filters ?? _filters,
                searches ?? _searches,
                sortFields ?? _sortFields,
                facets ?? _facets,
                highlights ?? _highlights,
                children ?? _children,
                spellCheck ?? _spellCheck,
                collapse ?? _collapse,
                start ?? _start,
                rows ?? _rows,
                ignoreDefaultQueries ?? _ignoreDefaultQueries);
        }
    }
}
