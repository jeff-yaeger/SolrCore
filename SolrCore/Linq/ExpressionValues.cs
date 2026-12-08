namespace SolrCore.Linq
{
    using System;
    using System.Globalization;
    using System.Linq.Expressions;
    using System.Reflection;

    internal static class ExpressionValues
    {
        public static bool References(Expression expression, ParameterExpression parameter)
        {
            var finder = new ParameterFinder(parameter);
            finder.Visit(expression);
            return finder.Found;
        }

        public static object? Evaluate(Expression expression)
        {
            switch (expression)
            {
                case ConstantExpression constant:
                    return ToSolrValue(constant.Value);
                case MemberExpression { Expression: ConstantExpression closure, Member: FieldInfo capturedVariable }:
                    return ToSolrValue(capturedVariable.GetValue(closure.Value));
                default:
                    var readValue = Expression.Lambda<Func<object?>>(Expression.Convert(expression, typeof(object))).Compile();
                    return ToSolrValue(readValue());
            }
        }

        // System.Text.Json saves enums as numbers, so search for the number too.
        public static object? ToSolrValue(object? value)
        {
            if (value is Enum enumValue)
            {
                return Convert.ChangeType(enumValue, Enum.GetUnderlyingType(enumValue.GetType()), CultureInfo.InvariantCulture);
            }

            return value;
        }

        private sealed class ParameterFinder : ExpressionVisitor
        {
            private readonly ParameterExpression _parameter;

            public ParameterFinder(ParameterExpression parameter)
            {
                _parameter = parameter;
            }

            public bool Found { get; private set; }

            protected override Expression VisitParameter(ParameterExpression node)
            {
                if (node == _parameter)
                {
                    Found = true;
                }

                return node;
            }
        }
    }
}
