namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;

    internal static class SelectedFields
    {
        // Returns null when the selector needs the whole document, like passing it to a method or reading a nested document.
        public static string[]? Find(LambdaExpression selector)
        {
            var finder = new FieldFinder(selector.Parameters[0]);
            finder.Visit(selector.Body);
            return finder.NeedsWholeDocument ? null : finder.FieldNames.Distinct().ToArray();
        }

        private sealed class FieldFinder : ExpressionVisitor
        {
            private readonly ParameterExpression _document;

            public FieldFinder(ParameterExpression document)
            {
                _document = document;
            }

            public List<string> FieldNames { get; } = new List<string>();

            public bool NeedsWholeDocument { get; private set; }

            protected override Expression VisitMember(MemberExpression node)
            {
                if (node.Expression == null || FieldPath.RemoveConversions(node.Expression) != _document)
                {
                    return base.VisitMember(node);
                }

                if (FieldPath.IsValueOrValues(node.Type))
                {
                    FieldNames.Add(FieldPath.GetFieldName(node.Member));
                }
                else
                {
                    NeedsWholeDocument = true;
                }

                return node;
            }

            protected override Expression VisitParameter(ParameterExpression node)
            {
                if (node == _document)
                {
                    NeedsWholeDocument = true;
                }

                return node;
            }
        }
    }
}
