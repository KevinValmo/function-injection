using FunctionInjection.AI;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace FunctionInjection.Mcp;

/// <summary>The functions of the catalog as tools of an MCP server.</summary>
public static class FunctionMcpServerBuilderExtensions
{
    /// <summary>
    /// Offers the functions the filter accepts as tools of the MCP server, next to the ones added in
    /// other ways: the name and the description are the ones of the catalog, the parameters the ones of
    /// the delegate. A tool finds its function in the services of the request that calls it.
    /// </summary>
    /// <param name="builder">The builder <c>AddMcpServer</c> returns.</param>
    /// <param name="filter">Which functions to offer. There is no default: a tool is something a model can do.</param>
    /// <param name="configure">Changes the options of a tool before it is made: its name, the hints (read only, destructive…).</param>
    public static IMcpServerBuilder WithFunctionTools(
        this IMcpServerBuilder builder,
        Func<FunctionMetadata, bool> filter,
        Action<FunctionMetadata, McpServerToolCreateOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(filter);

        builder.Services.AddOptions<McpServerOptions>().Configure<IServiceProvider>((options, services) =>
        {
            // The catalog is registered by the first function: without it there are no tools.
            var catalog = services.GetService<IFunctionCatalog>();
            if (catalog is null)
            {
                return;
            }

            var tools = options.ToolCollection ??= [];
            foreach (var function in catalog.Functions.Where(filter))
            {
                var toolOptions = new McpServerToolCreateOptions
                {
                    Services = services,
                    Name = FunctionToolName.For(function),
                    Description = function.Description,
                };
                configure?.Invoke(function, toolOptions);

                var delegateType = function.DelegateType;
                tools.Add(McpServerTool.Create(
                    FunctionToolName.InvokeMethod(delegateType),
                    request => (request.Services ?? services).GetRequiredService(delegateType),
                    toolOptions));
            }
        });

        return builder;
    }
}
