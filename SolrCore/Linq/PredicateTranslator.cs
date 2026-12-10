namespace SolrCore.Linq
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Reflection;
    using SolrCore.Query;
    using SolrCore.QueryBuilder;

    internal sealed class PredicateTranslator
    {
        private readonly ParameterExpression _entity;
        private readonly ParameterExpression? _parent;
        private readonly SavedEnumValues _savedEnumValues;

        private PredicateTranslator(ParameterExpression entity, ParameterExpression? parent, SavedEnumValues savedEnumValues)
        {
            _entity = entity;
            _parent = parent;
            _savedEnumValues = savedEnumValues;
        }

        public static Query Translate(LambdaExpression predicate, SavedEnumValues savedEnumValues)
        {
            return new PredicateTranslator(predicate.Parameters[0], parent: null, savedEnumValues).Translate(predicate.Body);
        }

        private static Query MatchNothing()
        {
            return new NegatedQuery(new AllQuery());
        }

        private static ExpressionType Mirror(ExpressionType comparison)
        {
            return comparison switch
            {
                ExpressionType.LessThan => ExpressionType.GreaterThan,
                ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                ExpressionType.GreaterThan => ExpressionType.LessThan,
                ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,
                _ => comparison
            };
        }

        private static Expression RemoveImplicitConversion(Expression expression)
        {
            return expression switch
            {
                MethodCallExpression { Method.Name: "op_Implicit", Arguments.Count: 1 } conversion => conversion.Arguments[0],
                UnaryExpression { Method.Name: "op_Implicit" } conversion => conversion.Operand,
                _ => expression
            };
        }

        private static Query TranslateComparison(string fieldName, ExpressionType comparison, object? value, Expression expression)
        {
            if (value == null)
            {
                return comparison switch
                {
                    ExpressionType.Equal => new NegatedQuery(new FieldExistsQuery(fieldName)),
                    ExpressionType.NotEqual => new FieldExistsQuery(fieldName),
                    _ => MatchNothing()
                };
            }

            return comparison switch
            {
                ExpressionType.Equal => new FieldValueQuery(fieldName, value),
                ExpressionType.NotEqual => new NegatedQuery(new FieldValueQuery(fieldName, value)),
                ExpressionType.GreaterThan => FieldRangeQuery.Above(fieldName, value, valueIsIncluded: false),
                ExpressionType.GreaterThanOrEqual => FieldRangeQuery.Above(fieldName, value, valueIsIncluded: true),
                ExpressionType.LessThan => FieldRangeQuery.Below(fieldName, value, valueIsIncluded: false),
                ExpressionType.LessThanOrEqual => FieldRangeQuery.Below(fieldName, value, valueIsIncluded: true),
                _ => throw Unsupported(expression)
            };
        }

        private static NotSupportedException Unsupported(Expression expression)
        {
            return new NotSupportedException($"SolrCore can't turn {expression} into a Solr query. Write that part as a SolrCore query instead, for example .Where(new Raw(\"name_s:*ike\")).");
        }

        private Query Translate(Expression expression)
        {
            if (!References(expression))
            {
                return ExpressionValues.Evaluate(expression) is true ? new AllQuery() : MatchNothing();
            }

            switch (expression)
            {
                case BinaryExpression { NodeType: ExpressionType.AndAlso or ExpressionType.And } both:
                    return TranslateAnd(both.Left, both.Right);
                case BinaryExpression { NodeType: ExpressionType.OrElse or ExpressionType.Or } either:
                    return TranslateOr(either.Left, either.Right);
                case UnaryExpression { NodeType: ExpressionType.Not } negation:
                    return new NegatedQuery(Translate(negation.Operand));
                case BinaryExpression comparison:
                    return TranslateComparison(comparison);
                case MethodCallExpression call:
                    return TranslateMethodCall(call);
                case MemberExpression { Member.Name: nameof(Nullable<int>.HasValue), Expression: { } nullableField } when FieldPath.IsNullable(nullableField.Type)
                    && FieldPath.TryGetFieldName(nullableField, _entity, out var fieldName):
                    return new FieldExistsQuery(fieldName);
                default:
                    return TranslateBooleanField(expression);
            }
        }

        private Query TranslateAnd(Expression left, Expression right)
        {
            if (!References(left))
            {
                return ExpressionValues.Evaluate(left) is true ? Translate(right) : MatchNothing();
            }

            if (!References(right))
            {
                return ExpressionValues.Evaluate(right) is true ? Translate(left) : MatchNothing();
            }

            return new AndOperator(Translate(left), Translate(right));
        }

        private Query TranslateOr(Expression left, Expression right)
        {
            if (!References(left))
            {
                return ExpressionValues.Evaluate(left) is true ? new AllQuery() : Translate(right);
            }

            if (!References(right))
            {
                return ExpressionValues.Evaluate(right) is true ? new AllQuery() : Translate(left);
            }

            return new OrOperator(Translate(left), Translate(right));
        }

        private Query TranslateBooleanField(Expression expression)
        {
            if (FieldPath.RemoveConversions(expression).Type == typeof(bool) && FieldPath.TryGetFieldName(expression, _entity, out var fieldName))
            {
                return new FieldValueQuery(fieldName, true);
            }

            throw Unsupported(expression);
        }

        private Query TranslateComparison(BinaryExpression comparison)
        {
            if (TryTranslateChildNullCheck(comparison, out var childCheck))
            {
                return childCheck;
            }

            if (FieldPath.TryGetFieldName(comparison.Left, _entity, out var fieldName) && !References(comparison.Right))
            {
                return TranslateComparison(fieldName, comparison.NodeType, EvaluateAsSaved(comparison.Left, comparison.Right, comparison), comparison);
            }

            if (FieldPath.TryGetFieldName(comparison.Right, _entity, out fieldName) && !References(comparison.Left))
            {
                return TranslateComparison(fieldName, Mirror(comparison.NodeType), EvaluateAsSaved(comparison.Right, comparison.Left, comparison), comparison);
            }

            throw Unsupported(comparison);
        }

        // An enum saved by name can only be matched, not compared by size, because Solr would compare the names as text.
        private object? EvaluateAsSaved(Expression field, Expression valueExpression, BinaryExpression comparison)
        {
            var value = ExpressionValues.Evaluate(valueExpression);
            if (!FieldPath.TryGetMember(field, _entity, out var member))
            {
                return value;
            }

            if (comparison.NodeType is not (ExpressionType.Equal or ExpressionType.NotEqual) && _savedEnumValues.IsSavedAsText(member))
            {
                throw new NotSupportedException($"{member.Name} is saved as text by its JsonConverter, so Solr can't tell which value is larger in {comparison}. Use == or Contains instead.");
            }

            return _savedEnumValues.ToSavedValue(member, value);
        }

        // Nested documents aren't a field Solr can search, so a null check on them asks whether the document has any children there.
        private bool TryTranslateChildNullCheck(BinaryExpression comparison, out Query childCheck)
        {
            childCheck = MatchNothing();
            var field = References(comparison.Left) ? comparison.Left : comparison.Right;
            var other = field == comparison.Left ? comparison.Right : comparison.Left;
            if (comparison.NodeType is not (ExpressionType.Equal or ExpressionType.NotEqual)
                || FieldPath.IsValueOrValues(field.Type)
                || References(other)
                || ExpressionValues.Evaluate(other) != null
                || !FieldPath.TryGetFieldName(field, _entity, out var childFieldName))
            {
                return false;
            }

            if (_parent != null)
            {
                throw Unsupported(comparison);
            }

            var hasChildren = new ChildMatchQuery(childFieldName, childFilter: null);
            childCheck = comparison.NodeType == ExpressionType.NotEqual ? hasChildren : new NegatedQuery(hasChildren);
            return true;
        }

        private Query TranslateMethodCall(MethodCallExpression call)
        {
            if (call.Method.DeclaringType == typeof(string))
            {
                return TranslateStringMethod(call);
            }

            if (call.Method.Name == nameof(Enumerable.Contains) && TryGetContainsParts(call, out var collection, out var item))
            {
                return TranslateContains(collection, item, call);
            }

            if (call.Method.DeclaringType == typeof(Enumerable) && call.Method.Name is nameof(Enumerable.Any) or nameof(Enumerable.All))
            {
                return TranslateChildMatch(call);
            }

            if (call.Method.DeclaringType == typeof(Solr) && call.Method.Name == nameof(Solr.Boost))
            {
                return TranslateBoost(call);
            }

            throw Unsupported(call);
        }

        private Query TranslateBoost(MethodCallExpression call)
        {
            if (References(call.Arguments[1]))
            {
                throw Unsupported(call);
            }

            var boost = (double)ExpressionValues.Evaluate(call.Arguments[1])!;
            if (!double.IsFinite(boost) || boost < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(call), boost, $"The boost in {call} must be zero or more. Solr doesn't accept negative boosts; use a boost between 0 and 1 to lower a score.");
            }

            return new BoostedQuery(Translate(call.Arguments[0]), boost);
        }

        private Query TranslateChildMatch(MethodCallExpression call)
        {
            var childType = call.Method.GetGenericArguments()[0];
            if (_parent != null || FieldPath.IsSingleValue(childType) || !FieldPath.TryGetFieldName(call.Arguments[0], _entity, out var childFieldName))
            {
                throw Unsupported(call);
            }

            if (call.Arguments.Count == 1)
            {
                return new ChildMatchQuery(childFieldName, childFilter: null);
            }

            if (call.Arguments[1] is not LambdaExpression childPredicate || ExpressionValues.References(childPredicate.Body, _entity))
            {
                throw Unsupported(call);
            }

            var childFilter = new PredicateTranslator(childPredicate.Parameters[0], _entity, _savedEnumValues).Translate(childPredicate.Body);
            if (call.Method.Name == nameof(Enumerable.Any))
            {
                return new ChildMatchQuery(childFieldName, childFilter);
            }

            // All is true when no child fails the condition, which also covers documents without children, the same as in C#.
            return new NegatedQuery(new ChildMatchQuery(childFieldName, new NegatedQuery(childFilter)));
        }

        private Query TranslateStringMethod(MethodCallExpression call)
        {
            if (call.Method.Name != nameof(string.StartsWith)
                || call.Object == null
                || call.Arguments.Count != 1
                || References(call.Arguments[0])
                || !FieldPath.TryGetFieldName(call.Object, _entity, out var fieldName))
            {
                throw Unsupported(call);
            }

            var prefix = ExpressionValues.Evaluate(call.Arguments[0])?.ToString() ?? throw new ArgumentNullException(nameof(call), $"The value passed to StartsWith in {call} is null.");
            return prefix.Length == 0 ? new FieldExistsQuery(fieldName) : new FieldPrefixQuery(fieldName, prefix);
        }

        private Query TranslateContains(Expression collection, Expression item, MethodCallExpression call)
        {
            if (FieldPath.TryGetMember(item, _entity, out var member) && !References(collection))
            {
                return TranslateOneOf(FieldPath.GetFieldName(member), ExpressionValues.Evaluate(collection) as IEnumerable, member);
            }

            if (FieldPath.TryGetMember(collection, _entity, out member) && !References(item))
            {
                var value = _savedEnumValues.ToSavedValue(member, ExpressionValues.Evaluate(item));
                return value == null ? MatchNothing() : new FieldValueQuery(FieldPath.GetFieldName(member), value);
            }

            throw Unsupported(call);
        }

        private Query TranslateOneOf(string fieldName, IEnumerable? values, MemberInfo member)
        {
            var candidates = values?.Cast<object?>().Select(value => _savedEnumValues.ToSavedValue(member, ExpressionValues.ToSolrValue(value))).ToArray() ?? Array.Empty<object?>();
            var matches = new List<Query>();
            foreach (var value in candidates.OfType<object>().Distinct())
            {
                matches.Add(new FieldValueQuery(fieldName, value));
            }

            if (candidates.Any(value => value == null))
            {
                matches.Add(new NegatedQuery(new FieldExistsQuery(fieldName)));
            }

            return matches.Count switch
            {
                0 => MatchNothing(),
                1 => matches[0],
                _ => new OrOperator(matches.ToArray())
            };
        }

        private bool TryGetContainsParts(MethodCallExpression call, out Expression collection, out Expression item)
        {
            if (call.Object != null && call.Arguments.Count == 1)
            {
                collection = call.Object;
                item = call.Arguments[0];
                return true;
            }

            var hasNoComparer = call.Arguments.Count == 2
                || (call.Arguments.Count == 3 && call.Arguments[2] is ConstantExpression { Value: null });
            if (call.Object == null && hasNoComparer)
            {
                collection = RemoveImplicitConversion(call.Arguments[0]);
                item = call.Arguments[1];
                return true;
            }

            collection = call;
            item = call;
            return false;
        }

        private bool References(Expression expression)
        {
            return ExpressionValues.References(expression, _entity);
        }
    }
}
