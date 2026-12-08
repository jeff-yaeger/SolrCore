namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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

            throw new ArgumentException($"Pick a property of the document, like p => p.Price. SolrCore can't use {fieldSelector} as a field.", nameof(fieldSelector));
        }

        public static bool IsSingleValue(Type type)
        {
            var valueType = Nullable.GetUnderlyingType(type) ?? type;
            return valueType.IsPrimitive
                || valueType.IsEnum
                || valueType == typeof(string)
                || valueType == typeof(decimal)
                || valueType == typeof(DateTime)
                || valueType == typeof(DateTimeOffset)
                || valueType == typeof(Guid);
        }

        public static bool IsValueOrValues(Type type)
        {
            if (IsSingleValue(type))
            {
                return true;
            }

            var elementType = type.IsArray
                ? type.GetElementType()
                : type.GetInterfaces().Append(type).FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
            return elementType != null && IsSingleValue(elementType);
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

        public static string GetFieldName(MemberInfo member)
        {
            return member.GetCustomAttribute<SolrFieldNameAttribute>(inherit: true)?.Name ?? member.Name;
        }
    }
}
