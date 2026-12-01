using System.IO.Pipelines;
using System.Text.Json;
using FunctionInjection.AI;
using FunctionInjection.Mcp;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace FunctionInjection.Tests;

/// <summary>The functions of the catalog as tools: for a chat client, and for an MCP server.</summary>
public sealed class FunctionToolTests
{
    private static bool IsTool(FunctionMetadata function) => function.Tags.Contains("tool");

    private static ServiceProvider BuildProvider(Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection().AddSampleServices().AddFunctions();
        configure?.Invoke(services);
        return services.BuildServiceProvider(validateScopes: true);
    }

    [Fact]
    public void The_functions_the_filter_accepts_become_tools_with_the_name_and_description_of_the_catalog()
    {
        using var provider = BuildProvider();

        var tools = provider.GetFunctionTools(IsTool);

        Assert.Equal(["Describe", "orders_find"], tools.Select(tool => tool.Name));
        Assert.Equal(["Describes a number.", "Finds an order by its number."], tools.Select(tool => tool.Description));
    }

    [Fact]
    public void The_parameters_of_a_tool_are_the_ones_of_the_delegate_without_the_cancellation_token()
    {
        using var provider = BuildProvider();

        var schema = provider.GetFunctionTools(IsTool).Single(tool => tool.Name == "orders_find").JsonSchema;

        var properties = schema.GetProperty("properties");
        Assert.Equal(["number"], properties.EnumerateObject().Select(property => property.Name));
        Assert.Equal("The number of the order.", properties.GetProperty("number").GetProperty("description").GetString());
    }

    [Fact]
    public async Task A_tool_calls_its_function()
    {
        await using var provider = BuildProvider();
        var describe = provider.GetFunctionTools(IsTool).Single(tool => tool.Name == "Describe");

        var result = await describe.InvokeAsync(new AIFunctionArguments { ["value"] = 5 }, TestContext.Current.CancellationToken);

        Assert.Equal("#5", Assert.IsType<JsonElement>(result).GetString());
    }

    [Fact]
    public async Task A_scoped_function_is_found_in_the_services_of_the_call()
    {
        await using var provider = BuildProvider();
        var find = provider.GetFunctionTools(IsTool).Single(tool => tool.Name == "orders_find");
        await using var scope = provider.CreateAsyncScope();

        var result = await find.InvokeAsync(
            new AIFunctionArguments { ["number"] = 7, Services = scope.ServiceProvider },
            TestContext.Current.CancellationToken);

        var order = Assert.IsType<JsonElement>(result);
        Assert.Equal(7, order.GetProperty("number").GetInt32());
        Assert.Equal(scope.ServiceProvider.GetRequiredService<Visit>().Id, order.GetProperty("visit").GetGuid());
    }

    [Fact]
    public async Task Tools_made_from_a_scope_work_without_services_in_the_call()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();
        var find = scope.ServiceProvider.GetFunctionTools(IsTool).Single(tool => tool.Name == "orders_find");

        var result = await find.InvokeAsync(new AIFunctionArguments { ["number"] = 7 }, TestContext.Current.CancellationToken);

        Assert.Equal(7, Assert.IsType<JsonElement>(result).GetProperty("number").GetInt32());
    }

    [Fact]
    public void The_options_of_a_tool_can_be_changed_before_it_is_made()
    {
        using var provider = BuildProvider();

        var tools = provider.GetFunctionTools(IsTool, (function, options) => options.Name = $"shop_{options.Name}");

        Assert.Equal(["shop_Describe", "shop_orders_find"], tools.Select(tool => tool.Name));
    }

    [Fact]
    public void Without_functions_there_are_no_tools()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();

        Assert.Empty(provider.GetFunctionTools(_ => true));
    }

    [Theory]
    [InlineData("orders.get-by-id", "orders_get-by-id")]
    [InlineData("Default<Int32>", "Default_Int32")]
    [InlineData("save_link", "save_link")]
    public void A_tool_name_has_only_the_characters_models_accept(string name, string expected)
    {
        var function = new FunctionMetadata { DelegateType = typeof(Action), Name = name };

        Assert.Equal(expected, FunctionToolName.For(function));
    }

    [Fact]
    public async Task An_mcp_server_offers_the_functions_as_tools_and_calls_them_in_the_scope_of_the_request()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var provider = BuildProvider(services => services
            .AddMcpServer()
            .WithFunctionTools(IsTool, (function, options) => options.ReadOnly = function.Name == "orders.find"));

        var toServer = new Pipe();
        var toClient = new Pipe();
        await using var server = McpServer.Create(
            new StreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()),
            provider.GetRequiredService<IOptions<McpServerOptions>>().Value,
            serviceProvider: provider);
        var running = server.RunAsync(cancellationToken);
        await using var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()),
            cancellationToken: cancellationToken);

        var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
        var find = Assert.Single(tools, tool => tool.Name == "orders_find");
        Assert.Equal(["Describe", "orders_find"], tools.Select(tool => tool.Name).Order(StringComparer.Ordinal));
        Assert.Equal("Finds an order by its number.", find.Description);
        Assert.True(find.ProtocolTool.Annotations?.ReadOnlyHint);
        Assert.Equal("The number of the order.", find.JsonSchema.GetProperty("properties").GetProperty("number").GetProperty("description").GetString());

        var result = await client.CallToolAsync(
            "orders_find",
            new Dictionary<string, object?> { ["number"] = 7 },
            cancellationToken: cancellationToken);

        Assert.NotEqual(true, result.IsError);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text;
        Assert.Equal(7, JsonDocument.Parse(text).RootElement.GetProperty("number").GetInt32());
    }
}
