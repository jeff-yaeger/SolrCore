namespace SolrCore.QueryBuilder
{
    using System.Collections.Generic;

    internal interface IParameterGroup
    {
        IEnumerable<IBuilder> GetParameters(Builder builder);
    }
}
