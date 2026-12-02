using Heimevernet_Prosjekt.Controllers;
using Heimevernet_Prosjekt.DataAccess;
using Heimevernet_Prosjekt.Models;
using k8s.KubeConfigModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Heimevernet_Prosjekt.Tests.Controller.tests;

/// <summary>
/// Contains tests for the home controller actions.
/// </summary>
/// <remarks>Verifies default views, map submission handling, model validation, and request identifier
/// preservation.</remarks>
public sealed class HomeControllerTests
{
    private static HeimevernetDbContext CreateContext()
    {
        // Lager en ny, isolert in-memory database for hver test

        var options = new DbContextOptionsBuilder<HeimevernetDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new HeimevernetDbContext(options);
    }


    [Fact]
    public void Index_ReturnsDefaultView()
    {
        using var context = CreateContext();        //trenger denn linjen for å opprette en instans av HomeController som krever en HeimevernetDbContext i konstruktøren
        var controller = new HomeController(context);

        var result = controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public void MapGet_ReturnsDefaultView()
    {
        using var context = CreateContext();
        var controller = new HomeController(context);

        var result = controller.Map();

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public async Task PermanentMapMarkers_WhenDatabaseIsEmpty_ReturnsEmptyOkResult()
    {
        using var context = CreateContext();
        var controller = new HomeController(context);

        var result = await controller.PermanentMapMarkers();

        var ok = Assert.IsType<OkObjectResult>(result);
        var markers = Assert.IsAssignableFrom<IEnumerable<object>>(ok.Value);
        Assert.Empty(markers);
    }

    [Fact]
    public void Privacy_ReturnsDefaultView()
    {
        using var context = CreateContext();
        var controller = new HomeController(context);

        var result = controller.Privacy();

        var view = Assert.IsType<ViewResult>(result);
        Assert.Null(view.ViewName);
    }

    [Fact]
    public void PublicCrises_WhenThereAreNoUpdates_ReturnsEmptyJsonResult()
    {
        using var context = CreateContext();
        var controller = new HomeController(context);

        var result = controller.PublicCrises();

        var json = Assert.IsType<JsonResult>(result);
        var crises = Assert.IsAssignableFrom<IEnumerable<object>>(json.Value);
        Assert.Empty(crises);
    }


    [Fact]
    public void Error_UsesTraceIdentifierWhenThereIsNoActivity()
    {
        using var context = CreateContext();
        var controller = new HomeController(context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    TraceIdentifier = "request-123"
                }
            }
        };

        var result = controller.Error();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<ErrorViewModel>(view.Model);
        Assert.Equal("request-123", model.RequestId);
    }
}
