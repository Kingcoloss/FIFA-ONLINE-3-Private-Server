using FO3.Application;

namespace FO3.Server;

/// <summary>appsettings.json "Fo3" (environment: Fo3__Mode=Private, Fo3__Https__Bind=127.0.0.2 and so on).</summary>
public sealed class Fo3Options
{
    /// <summary>Solo (default) or Private, chosen when the server is deployed.</summary>
    public DeployMode Mode { get; set; } = DeployMode.Solo;
    /// <summary>The address the game reaches this server on, told to it for the messenger.</summary>
    public string Address { get; set; } = "127.0.0.1";
    /// <summary>The folder with responses/, assets/, externalAssets/ and cdn/ (relative = under the repository, or the working folder outside one).</summary>
    public string Data { get; set; } = ".";
    /// <summary>The folder with what comes from the client's files: fifadb.sqlite and three .json (relative = as <see cref="Data"/>).</summary>
    public string ClientData { get; set; } = "gamedata";
    public HttpsOptions Https { get; set; } = new();
    public AdminOptions Admin { get; set; } = new();
    public MessengerOptions Messenger { get; set; } = new();

    public sealed class HttpsOptions
    {
        /// <summary>The address 443 is bound on; 127.0.0.2 with a hosts entry keeps clear of another program.</summary>
        public string Bind { get; set; } = "0.0.0.0";
        /// <summary>fifazf.exe calls https://APSEODESK172 on 443; only tests use another port.</summary>
        public int Port { get; set; } = 443;
        /// <summary>The PEM with the certificate and its key, made at the first start (relative = under the repository, or the working folder outside one).</summary>
        public string CertPem { get; set; } = "certs/server.pem";
    }

    public sealed class AdminOptions
    {
        /// <summary>Plain http for the server's owner: loopback, never the game's address.</summary>
        public string Bind { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 8088;
    }

    public sealed class MessengerOptions
    {
        public string Bind { get; set; } = "0.0.0.0";
        public int Port { get; set; } = 28002;
    }
}
