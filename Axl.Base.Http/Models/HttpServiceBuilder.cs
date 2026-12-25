using System;
using System.Collections.Generic;
using Axl.Base.Http.Services;
using Axl.Base.Interfaces;
using Axl.Base.Statics;

namespace Axl.Base.Http.Models
{
    /// <summary>
    /// Fluent builder to configure and construct an <see cref="HttpService"/> instance.
    /// Provides built-in token security (encrypted in memory).
    /// </summary>
    public class HttpServiceBuilder
    {
        private readonly HttpConfig _config = new HttpConfig();
        private ILog _log;

        public static HttpServiceBuilder Create() => new HttpServiceBuilder();

        public HttpServiceBuilder WithBaseUrl(string baseUrl)
        {
            _config.BaseUrl = baseUrl;
            return this;
        }

        public HttpServiceBuilder WithTimeout(int timeoutSeconds)
        {
            _config.TimeoutSeconds = timeoutSeconds;
            return this;
        }

        public HttpServiceBuilder WithTimeoutMilliseconds(int timeoutMs)
        {
            _config.TimeoutSeconds = Math.Max(1, (int)Math.Ceiling(timeoutMs / 1000.0));
            return this;
        }

        public HttpServiceBuilder WithUserAgent(string userAgent)
        {
            _config.UserAgent = userAgent;
            return this;
        }

        public HttpServiceBuilder AllowSelfSignedCertificates(bool allow = true)
        {
            _config.IsDeveloperMode = allow;
            return this;
        }

        public HttpServiceBuilder WithLogger(ILog log)
        {
            _log = log;
            return this;
        }

        /// <summary>
        /// Configures Bearer Token authentication. The token will be encrypted internally in memory.
        /// </summary>
        public HttpServiceBuilder WithBearerToken(string token)
        {
            _config.AuthMode = HttpAuthMode.BearerToken;
            _config.UseAuth = true;
            _config.StaticToken = token;
            return this;
        }

        /// <summary>
        /// Configures API Key header authentication (e.g. "X-API-KEY" or "ApiKey").
        /// The key will be encrypted internally in memory.
        /// </summary>
        public HttpServiceBuilder WithApiKey(string headerName, string apiKey)
        {
            _config.AuthMode = HttpAuthMode.ApiKeyHeader;
            _config.UseAuth = true;
            _config.ApiKeyHeaderName = headerName ?? "X-API-KEY";
            _config.StaticToken = apiKey;
            return this;
        }

        /// <summary>
        /// Configures automatic authentication via credentials login endpoint.
        /// </summary>
        public HttpServiceBuilder WithAutoLogin(
            string username, 
            string password, 
            string authEndpoint = "/api/auth/login",
            string userField = "username", 
            string passwordField = "password", 
            string tokenKey = "access_token", 
            string expirationKey = "expires_in")
        {
            _config.AuthMode = HttpAuthMode.AutoLogin;
            _config.UseAuth = true;
            _config.Username = username;
            _config.Password = password;
            _config.AuthEndpoint = authEndpoint;
            _config.UserField = userField;
            _config.PasswordField = passwordField;
            _config.TokenKey = tokenKey;
            _config.ExpirationKey = expirationKey;
            return this;
        }

        public HttpServiceBuilder WithoutAuth()
        {
            _config.AuthMode = HttpAuthMode.None;
            _config.UseAuth = false;
            return this;
        }

        public HttpServiceBuilder WithHeader(string name, string value)
        {
            if (!string.IsNullOrEmpty(name))
            {
                _config.CustomHeaders[name] = value;
            }
            return this;
        }

        public HttpConfig BuildConfiguration() => _config;

        public HttpService Build()
        {
            return new HttpService(_config, _log);
        }
    }
}
