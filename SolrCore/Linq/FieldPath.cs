namespace SolrCore.Linq
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq.Expressions;
    using System.Reflection;
    using Models;

    internal static class FieldPath
    {
        public static bool TryGetFieldName(Expression expression, ParameterExpression entity, [NotNullWhen(true)] out string? fieldName)
        {
            var field = RemoveConversions(expression);
            if (field is MemberExpression { Member.Name: nameof(Nullable<int>.Value), Expression: { } nullableField } && IsNullable(nullableField.Type))
            {
                field = RemoveConversions(nullableField);
            }

            if (field is MemberExpression { Expression: { } owner } member && RemoveConversions(owner) == entity)
            {
                fieldName = GetFieldName(member.Member);
                return true;
            }

            fieldName = null;
            return false;
        }

        public static string GetFieldName(LambdaExpression fieldSelector)
        {
            if (TryGetFieldName(fieldSelector.Body, fieldSelector.Parameters[0], out var fieldName))
            {
                return fieldName;
            }

            throw new ArgumentException($"Pick a property of the document, like p => p.Price. SolrCore can't sort, facet or highlight by {fieldSelector}.", nameof(fieldSelector));
        }

        public static bool IsNullable(Type type)
        {
            return Nullable.GetUnderlyingType(type) != null;
        }

        public static Expression RemoveConversions(Expression expression)
        {
            var unwrapped = expression;
            while (unwrapped is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
            {
                unwrapped = conversion.Operand;
            }

            return unwrapped;
        }

        private static string GetFieldName(MemberInfo member)
        {
            return member.GetCustomAttribute<SolrFieldNameAttribute>(inherit: true)?.Name ?? member.Name;
        }
    }
}
