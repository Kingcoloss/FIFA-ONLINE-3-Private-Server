using FO3.Server;

var app = ServerApp.Build(args);
await ServerApp.InitialiseAsync(app.Services);
await app.RunAsync();
