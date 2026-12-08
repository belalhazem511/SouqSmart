using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace SouqSmart.API.Routing;

/// <summary>
/// Lower-cases controller route templates so URLs stay consistent with the
/// existing <c>/api/v1</c> contract regardless of C# naming.
/// </summary>
public sealed class LowercaseRouteConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            foreach (var selector in controller.Selectors)
            {
                if (selector.AttributeRouteModel?.Template is not { } template)
                {
                    continue;
                }

                selector.AttributeRouteModel = new AttributeRouteModel(
                    new RouteAttribute(template.ToLowerInvariant()));
            }
        }
    }
}
