global using System.Net;
global using System.Net.Http.Json;
global using FluentAssertions;
global using Microsoft.AspNetCore.Mvc.Testing;
global using Xunit;

// S10 introduces the `ServiceProvider` domain entity; existing database tests use the DI
// `ServiceProvider` type. Keep those tests resolving to the DI container.
global using ServiceProvider = Microsoft.Extensions.DependencyInjection.ServiceProvider;
