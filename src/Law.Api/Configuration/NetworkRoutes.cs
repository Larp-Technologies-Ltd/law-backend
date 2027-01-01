using Law.Api.Controllers;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Law.Api.Configuration;

internal sealed class NetworkRoutes(bool bridge, bool chats) : IApplicationModelConvention
{
    public void Apply(ApplicationModel app)
    {
        foreach (var controller in app.Controllers.ToArray())
        {
            var type = controller.ControllerType;
            if ((!bridge || !chats) &&
                (type == typeof(BridgeConsentController) || type == typeof(UserConsentController)))
                app.Controllers.Remove(controller);
            if (!bridge && type == typeof(AgentNetworkController))
                controller.Actions.Remove(controller.Actions.Single(a =>
                    a.ActionMethod.Name == nameof(AgentNetworkController.Heartbeat)));
        }
    }
}
