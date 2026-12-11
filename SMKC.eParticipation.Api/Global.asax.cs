using System;
using System.Web;
using System.Web.Http;

namespace SMKC.eParticipation.Api
{
    public class WebApiApplication : HttpApplication
    {
        protected void Application_Start()
        {
            GlobalConfiguration.Configure(WebApiConfig.Register);
        }

        protected void Application_BeginRequest()
        {
            Response.Headers.Remove("Server");
            Response.Headers.Set("X-Content-Type-Options", "nosniff");
            Response.Headers.Set("X-Frame-Options", "DENY");
            Response.Headers.Set("Referrer-Policy", "no-referrer");
        }
    }
}
