namespace FO3.Application;

/// <summary>How this server is deployed (Fo3:Mode). Same code and database schema in both.</summary>
public enum DeployMode
{
    /// <summary>One account, made at the first start, no sign-in.</summary>
    Solo,
    /// <summary>Accounts with sign-in; none is made by the server itself.</summary>
    Private,
}
