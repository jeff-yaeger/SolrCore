namespace SolrCore.Connection
{
    using System;
    using System.Diagnostics;
    using System.Globalization;
    using System.Net;

    // Tag names follow the OpenTelemetry semantic conventions for database client spans.
    internal static class SolrActivities
    {
        private static readonly ActivitySource Source = new ActivitySource(SolrCoreTracing.ActivitySourceName, typeof(SolrActivities).Assembly.GetName().Version?.ToString());

        public static Activity? Start(string operation, string coreName, Uri? baseAddress)
        {
            var activity = Source.StartActivity($"{operation} {coreName}", ActivityKind.Client);
            if (activity is not { IsAllDataRequested: true })
            {
                return activity;
            }

            activity.SetTag("db.system.name", "solr");
            activity.SetTag("db.collection.name", coreName);
            activity.SetTag("db.operation.name", operation);
            if (baseAddress != null)
            {
                activity.SetTag("server.address", baseAddress.Host);
                activity.SetTag("server.port", baseAddress.Port);
            }

            return activity;
        }

        public static void SetStatusCode(Activity? activity, HttpStatusCode statusCode)
        {
            activity?.SetTag("db.response.status_code", ((int)statusCode).ToString(CultureInfo.InvariantCulture));
        }

        public static void SetError(Activity? activity, Exception exception)
        {
            if (activity == null)
            {
                return;
            }

            // Solr's own error message can repeat the query, which can hold user data, so only its status code is recorded.
            if (exception is SolrException solrException)
            {
                var statusCode = ((int)solrException.StatusCode).ToString(CultureInfo.InvariantCulture);
                activity.SetStatus(ActivityStatusCode.Error, $"Solr returned {statusCode}");
                activity.SetTag("error.type", statusCode);
                return;
            }

            activity.SetStatus(ActivityStatusCode.Error, exception.Message);
            activity.SetTag("error.type", exception.GetType().FullName);
        }
    }
}
