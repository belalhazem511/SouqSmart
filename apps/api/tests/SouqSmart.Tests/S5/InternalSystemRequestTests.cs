using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Application.Features.Catalog.Offers;
using SouqSmart.Application.Features.Orders;

namespace SouqSmart.Tests.S5;

/// <summary>
/// An internal worker request runs without a caller, so the marker that grants that must stay a
/// closed set and must never reach HTTP. Two guards: only the expiry sweep implements the marker,
/// and no controller accepts one as a parameter or returns one.
/// </summary>
public sealed class InternalSystemRequestTests
{
    [Fact]
    public void Only_the_expiry_sweeps_and_stock_commands_are_internal_requests()
    {
        var internalRequests = typeof(ExpireReservationsCommand).Assembly
            .GetTypes()
            .Where(type => type.IsClass
                           && !type.IsAbstract
                           && typeof(IInternalSystemRequest).IsAssignableFrom(type))
            .ToArray();

        // S9 adds the quotation expiry sweep and S10 the consultation expiry sweep as internal
        // system requests (real DI, no controller).
        internalRequests.Should().HaveCount(7);
        internalRequests.Should().Contain(typeof(ExpireReservationsCommand));
        internalRequests.Should().Contain(typeof(ExpireUnpaidOrdersCommand));
        internalRequests.Should().Contain(typeof(SouqSmart.Application.Features.Quotations.ExpireQuotationsCommand));
        internalRequests.Should().Contain(typeof(SouqSmart.Application.Features.Consultations.ExpireConsultationsCommand));
        internalRequests.Should().Contain(typeof(ReserveStockCommand));
        internalRequests.Should().Contain(typeof(ReleaseStockReservationCommand));
        internalRequests.Should().Contain(typeof(ConfirmStockReservationCommand));
    }

    [Fact]
    public void No_controller_accepts_or_returns_an_internal_request()
    {
        var controllers = typeof(Program).Assembly
            .GetTypes()
            .Where(type => type.IsClass && !type.IsAbstract && typeof(ControllerBase).IsAssignableFrom(type))
            .ToArray();

        controllers.Should().NotBeEmpty();

        foreach (var controller in controllers)
        {
            foreach (var method in controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var surfaces = method.GetParameters().Select(parameter => parameter.ParameterType)
                    .Append(method.ReturnType);

                surfaces.Should().NotContain(
                    type => MentionsInternalRequest(type),
                    $"{controller.Name}.{method.Name} must not expose an internal worker request");
            }
        }
    }

    private static bool MentionsInternalRequest(Type type)
    {
        if (typeof(IInternalSystemRequest).IsAssignableFrom(type))
        {
            return true;
        }

        return type.IsGenericType
               && type.GetGenericArguments().Any(MentionsInternalRequest);
    }
}
