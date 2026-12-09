namespace SolrCore.Linq
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Reflection;
    using Models;

    internal static class FieldPath
    {
        public static bool TryGetFieldName(Expression expression, ParameterExpression entity, [NotNullWhen(true)] out string? fieldName)
        {
            fieldName = TryGetMember(expression, entity, out var member) ? GetFieldName(member) : null;
            return fieldName != null;
        }

        public static string GetFieldName(LambdaExpression fieldSelector)
        {
            return GetFieldName(GetMember(fieldSelector));
        }

        public static string GetFieldName(MemberInfo member)
        {
            return member.GetCustomAttribute<SolrFieldNameAttribute>(inherit: true)?.Name ?? member.Name;
        }

        public static string GetPropertyName(LambdaExpression fieldSelector)
        {
            return GetMember(fieldSelector).Name;
        }

        public static bool CanBeNull(LambdaExpression fieldSelector)
        {
            var type = GetMember(fieldSelector) switch
            {
                PropertyInfo property => property.PropertyType,
                FieldInfo field => field.FieldType,
                _ => fieldSelector.ReturnType
            };
            return !type.IsValueType || IsNullable(type);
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

            var elementType = GetElementType(type);
            return elementType != null && IsSingleValue(elementType);
        }

        public static Type? GetElementType(Type type)
        {
            return type.IsArray
                ? type.GetElementType()
                : type.GetInterfaces().Append(type).FirstOrDefault(candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEnumerable<>))?.GetGenericArguments()[0];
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

        private static MemberInfo GetMember(LambdaExpression fieldSelector)
        {
            if (TryGetMember(fieldSelector.Body, fieldSelector.Parameters[0], out var member))
            {
                return member;
            }

            throw new ArgumentException($"Pick a property of the document, like p => p.Price. SolrCore can't use {fieldSelector} as a field.", nameof(fieldSelector));
        }

        public static bool TryGetMember(Expression expression, ParameterExpression entity, [NotNullWhen(true)] out MemberInfo? member)
        {
            var field = RemoveConversions(expression);
            if (field is MemberExpression { Member.Name: nameof(Nullable<int>.Value), Expression: { } nullableField } && IsNullable(nullableField.Type))
            {
                field = RemoveConversions(nullableField);
            }

            member = field is MemberExpression { Expression: { } owner } memberAccess && RemoveConversions(owner) == entity ? memberAccess.Member : null;
            return member != null;
        }
    }
}
