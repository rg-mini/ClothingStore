using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;

namespace ClothingStore.Services
{
    public interface IRazorViewRenderer
    {
        Task<string> RenderToStringAsync<TModel>(string viewName, TModel model);
    }

    public class RazorViewRenderer : IRazorViewRenderer
    {
        private readonly IRazorViewEngine _viewEngine;
        private readonly ITempDataProvider _tempDataProvider;
        private readonly IServiceProvider _serviceProvider;

        public RazorViewRenderer(IRazorViewEngine viewEngine, ITempDataProvider tempDataProvider, IServiceProvider serviceProvider)
        {
            _viewEngine = viewEngine;
            _tempDataProvider = tempDataProvider;
            _serviceProvider = serviceProvider;
        }

        public async Task<string> RenderToStringAsync<TModel>(string viewName, TModel model)
        {
            var httpContext = new DefaultHttpContext { RequestServices = _serviceProvider };
            var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());

            ViewEngineResult viewResult;

            if (viewName.StartsWith("/") || viewName.StartsWith("~/"))
            {
                // Explicit path — e.g. "/Views/EmailTemplates/PasswordReset.cshtml"
                var executingPath = viewName.StartsWith("~/") ? viewName : "~" + viewName;
                viewResult = _viewEngine.GetView(executingFilePath: null, viewPath: executingPath, isMainPage: false);
            }
            else
            {
                // Short name — normal search locations apply
                viewResult = _viewEngine.FindView(actionContext, viewName, isMainPage: false);
            }
            if (viewResult.View is null)
                throw new InvalidOperationException($"Email view '{viewName}' not found.");

            using var writer = new StringWriter();

            var viewData = new ViewDataDictionary<TModel>(new EmptyModelMetadataProvider(), new ModelStateDictionary())
            {
                Model = model
            };

            var viewContext = new ViewContext(
                actionContext,
                viewResult.View,
                viewData,
                new TempDataDictionary(httpContext, _tempDataProvider),
                writer,
                new HtmlHelperOptions());

            await viewResult.View.RenderAsync(viewContext);
            return writer.ToString();
        }
    }
}