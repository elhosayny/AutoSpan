var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("autospan-sample", "../AutoSpan.Samples.WebApi/AutoSpan.Samples.WebApi.csproj");

builder.Build().Run();

