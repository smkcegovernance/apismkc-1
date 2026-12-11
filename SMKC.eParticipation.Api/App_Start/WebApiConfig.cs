using System.Configuration;
using System.Web.Http;
using System.Web.Http.Cors;
using Newtonsoft.Json.Serialization;
using SMKC.eParticipation.Api.Security;

namespace SMKC.eParticipation.Api
{
    public static class WebApiConfig
    {
        public static void Register(HttpConfiguration config)
        {
            config.MapHttpAttributeRoutes();
            config.Routes.MapHttpRoute(
                name: "EpDefault",
                routeTemplate: "api/v1/eparticipation/{controller}/{id}",
                defaults: new { id = RouteParameter.Optional });

            var origins = ConfigurationManager.AppSettings["Ep_ApprovedOrigins"];
            if (!string.IsNullOrWhiteSpace(origins))
            {
                config.EnableCors(new EnableCorsAttribute(origins, "*", "*"));
            }

            config.MessageHandlers.Add(new CorrelationIdHandler());
            config.MessageHandlers.Add(new PortalAuthenticationHandler());

            config.Formatters.Remove(config.Formatters.XmlFormatter);
            config.Formatters.JsonFormatter.SerializerSettings.ContractResolver =
                new CamelCasePropertyNamesContractResolver();

            config.Filters.Add(new EpUnhandledExceptionFilter());
        }
    }
}
