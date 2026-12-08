using System;
using System.Net;

namespace EmbyProxy
{
    /// <summary>
    /// Selects and logs the route using the settings available at each proxy lookup.
    /// </summary>
    internal sealed class LoggingWebProxy : IWebProxy, ICredentials
    {
        private readonly Func<IWebProxy> _getConfiguredProxy;
        private readonly Func<bool> _isLoggingEnabled;
        private readonly IWebProxy _originalProxy;
        private readonly ICredentials _defaultCredentials;

        public LoggingWebProxy(Func<IWebProxy> getConfiguredProxy, Func<bool> isLoggingEnabled,
            IWebProxy originalProxy, ICredentials defaultCredentials)
        {
            _getConfiguredProxy = getConfiguredProxy;
            _isLoggingEnabled = isLoggingEnabled;
            _originalProxy = originalProxy;
            _defaultCredentials = defaultCredentials;
            // SocketsHttpHandler caches this provider when it first sends a request.
            Credentials = this;
        }

        public ICredentials Credentials { get; set; }

        public Uri GetProxy(Uri destination)
        {
            var configuredProxy = _getConfiguredProxy();
            var proxy = configuredProxy ?? _originalProxy;
            var address = proxy != null && !proxy.IsBypassed(destination) ? proxy.GetProxy(destination) : null;
            if (address == destination)
            {
                address = null;
            }

            if (IsLoggingEnabled())
            {
                var kind = configuredProxy != null
                    ? address == null ? RequestKind.Bypassed : RequestKind.Proxied
                    : address == null ? RequestKind.Direct : RequestKind.OtherProxy;
                RequestLog.Record(destination, kind);
            }

            return address;
        }

        // Keep route selection in GetProxy so both decisions use the same settings.
        public bool IsBypassed(Uri host) => false;

        NetworkCredential ICredentials.GetCredential(Uri uri, string authType)
        {
            var credentials = uri is ProxySettings.ProxyEndpoint endpoint
                ? endpoint.Credentials
                : _originalProxy?.Credentials ?? _defaultCredentials;
            return credentials?.GetCredential(uri, authType);
        }

        private bool IsLoggingEnabled()
        {
            try
            {
                return _isLoggingEnabled != null && _isLoggingEnabled();
            }
            catch
            {
                return false;
            }
        }
    }
}
