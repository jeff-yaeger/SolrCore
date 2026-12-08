namespace SolrCore.QueryBuilder
{
    using System;
    using System.Collections.Generic;
    using SolrCore.Query;

    /// <summary>A piece of a Solr search, such as a clause, a filter or a parameter. Combine clauses with <c>&amp;</c>, <c>|</c> and <c>!</c>, or with <see cref="And(Query)"/>, <see cref="Or(Query)"/> and <see cref="Not"/>.</summary>
    public abstract class Query : IQuery
    {
        /// <summary>Writes the piece as Solr text.</summary>
        /// <param name="dto">Holds the field names and default queries to use.</param>
        /// <returns>The Solr text, for example <c>name_s:red</c>.</returns>
        public abstract string Render(Builder dto);

        /// <summary>Adds the piece to the text being built in <see cref="Builder.Sb"/>.</summary>
        /// <param name="dto">Holds the text being built, and the field names and default queries to use.</param>
        public virtual void Build(Builder dto)
        {
            dto.Sb.Append(Render(dto));
        }

        /// <summary>Runs a build step and returns all the text built so far.</summary>
        /// <param name="build">The build step.</param>
        /// <param name="dto">Holds the text being built.</param>
        /// <returns>The text built so far.</returns>
        protected static string Render(Action<Builder> build, Builder dto)
        {
            build(dto);
            return dto.Sb.ToString();
        }

        /// <summary>Finds the Solr field name for a property.</summary>
        /// <param name="name">The property name, or the Solr field name.</param>
        /// <param name="translationDictionary">Solr field names by property name.</param>
        /// <returns>The Solr field name, or <paramref name="name"/> when there is none.</returns>
        protected static string GetFieldName(string name, IDictionary<string, string>? translationDictionary)
        {
            if (translationDictionary == null)
            {
                return name;
            }

            return translationDictionary.TryGetValue(name, out var translatedName) ? translatedName : name;
        }

        /// <summary>Matches documents that match this clause or the other one.</summary>
        /// <param name="queryBuilder">The other clause.</param>
        /// <returns><c>(this OR other)</c>.</returns>
        public Query Or(Query queryBuilder)
        {
            return new OrOperator(this, queryBuilder);
        }

        /// <summary>Matches documents that match this clause and the other one.</summary>
        /// <param name="queryBuilder">The other clause.</param>
        /// <returns><c>(this AND other)</c>.</returns>
        public Query And(Query queryBuilder)
        {
            return new AndOperator(this, queryBuilder);
        }

        /// <summary>Matches documents that match this clause or any of the others.</summary>
        /// <param name="queryBuilder">The other clauses.</param>
        /// <returns><c>(this OR (a OR b))</c>.</returns>
        public Query Or(params Query[] queryBuilder)
        {
            return new OrOperator(this, new OrOperator(queryBuilder));
        }

        /// <summary>Matches documents that match this clause and all of the others.</summary>
        /// <param name="queryBuilder">The other clauses.</param>
        /// <returns><c>(this AND (a AND b))</c>.</returns>
        public Query And(params Query[] queryBuilder)
        {
            return new AndOperator(this, new AndOperator(queryBuilder));
        }

        /// <summary>Leaves out documents that match this clause.</summary>
        /// <returns><c>NOT this</c>.</returns>
        public Query Not()
        {
            return new NotOperator(this);
        }

        /// <summary>Makes matches of this clause count more, or less, toward the relevance score.</summary>
        /// <param name="boost">The weight, written with one decimal place. Above 1 counts more.</param>
        /// <returns><c>this^boost</c>.</returns>
        public Query Boost(double boost)
        {
            return new Boost(this, boost);
        }

        /// <summary>Matches documents that match either clause.</summary>
        /// <param name="query1">The first clause.</param>
        /// <param name="query2">The second clause.</param>
        /// <returns><c>(first OR second)</c>.</returns>
        public static Query operator |(Query query1, Query query2)
        {
            return new OrOperator(query1, query2);
        }

        /// <summary>Matches documents that match both clauses.</summary>
        /// <param name="query1">The first clause.</param>
        /// <param name="query2">The second clause.</param>
        /// <returns><c>(first AND second)</c>.</returns>
        public static Query operator &(Query query1, Query query2)
        {
            return new AndOperator(query1, query2);
        }

        /// <summary>Matches documents that match both clauses, the same as <c>&amp;</c>.</summary>
        /// <param name="query1">The first clause.</param>
        /// <param name="query2">The second clause.</param>
        /// <returns><c>(first AND second)</c>.</returns>
        public static Query operator +(Query query1, Query query2)
        {
            return new AndOperator(query1, query2);
        }

        /// <summary>Leaves out documents that match the clause.</summary>
        /// <param name="query">The clause.</param>
        /// <returns><c>NOT clause</c>.</returns>
        public static Query operator !(Query query)
        {
            return new NotOperator(query);
        }
    }
}