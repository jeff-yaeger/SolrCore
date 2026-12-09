namespace SolrCore.Linq
{
    using System;
    using System.Collections;
    using System.Diagnostics.CodeAnalysis;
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

        public static string GetFieldName(Expression field, ParameterExpression entity, LambdaExpression fieldSelector)
        {
            return GetFieldName(GetMember(field, entity, fieldSelector));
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

        // Looks at the type and its base types rather than its interfaces, which trimming for Native AOT doesn't promise to keep.
        public static Type? GetElementType(Type type)
        {
            if (type.IsArray)
            {
                return type.GetElementType();
            }

            if (!typeof(IEnumerable).IsAssignableFrom(type))
            {
                return null;
            }

            for (var candidate = type; candidate != null; candidate = candidate.BaseType)
            {
                if (candidate.IsGenericType && candidate.GetGenericArguments() is [var elementType])
                {
                    return elementType;
                }
            }

            return null;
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
            return GetMember(fieldSelector.Body, fieldSelector.Parameters[0], fieldSelector);
        }

        private static MemberInfo GetMember(Expression field, ParameterExpression entity, LambdaExpression fieldSelector)
        {
            if (TryGetMember(field, entity, out var member))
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
