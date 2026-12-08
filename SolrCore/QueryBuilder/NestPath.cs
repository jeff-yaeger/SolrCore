namespace SolrCore.QueryBuilder
{
    using System;

    /// <summary>The path of nested documents, as the property names they're nested under, for <see cref="PlusNestPath"/> and <see cref="MinusNestPath"/>.</summary>
    public class NestPath : Query
    {
        private NestPathStyle _nestPathStyle = NestPathStyle.Plus;
        private string[] _paths;

        /// <summary>Creates the path.</summary>
        /// <param name="paths">The names, from the top-level document down.</param>
        public NestPath(params string[] paths)
        {
            _paths = paths;
        }

        /// <summary>Changes how the path is written. <see cref="NestPathStyle.Minus"/> adds a wildcard at the end and escapes it for use inside quotes.</summary>
        /// <param name="backslash">The style to use.</param>
        public void ChangeStyle(NestPathStyle backslash)
        {
            _nestPathStyle = backslash;

            if (_nestPathStyle == NestPathStyle.Minus)
            {
                Array.Resize(ref _paths, _paths.Length + 1);
                _paths[_paths.Length - 1] = "*";
            }
        }

        internal NestPath CopyWithMinusStyle()
        {
            var copy = new NestPath((string[])_paths.Clone());
            copy.ChangeStyle(NestPathStyle.Minus);
            return copy;
        }

        /// <inheritdoc />
        public override string Render(Builder dto)
        {
            return Render(Build, dto);
        }

        /// <inheritdoc />
        public override void Build(Builder dto)
        {
            var slash = _nestPathStyle == NestPathStyle.Minus ? "\\\\/" : "\\/";
            if (_nestPathStyle == NestPathStyle.Plus || _paths.Length > 1)
            {
                foreach (var path in _paths)
                {
                    dto.Sb.Append(slash);
                    dto.Sb.Append(path);
                }
            }
            else
            {
                dto.Sb.Append(_paths[0]);
            }
        }
    }
}