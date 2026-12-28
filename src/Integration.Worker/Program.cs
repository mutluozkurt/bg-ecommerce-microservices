using Shared.Logging;

var builder = Host.CreateApplicationBuilder(args);

builder.AddAppLogging();

var host = builder.Build();

host.Run();
