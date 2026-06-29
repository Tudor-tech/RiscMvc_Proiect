using System.Web.Mvc;
using System.Web.Routing;

namespace RiscMvc
{
    public class MvcApplication : System.Web.HttpApplication
    {
        protected void Application_Start()
        {
            AreaRegistration.RegisterAllAreas();
            RouteConfig.RegisterRoutes(RouteTable.Routes);
        }
    }

    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            routes.IgnoreRoute("{resource}.axd/{*pathInfo}");

            // Default route → Pipeline/Index
            routes.MapRoute(
                name:    "Default",
                url:     "{controller}/{action}/{id}",
                defaults: new { controller = "Pipeline", action = "Index",
                                id = UrlParameter.Optional }
            );
        }
    }
}
