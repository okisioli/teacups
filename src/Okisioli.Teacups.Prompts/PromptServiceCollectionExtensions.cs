using Okisioli.Teacups.Prompts;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Markdown prompts with the application's dependency injection container.</summary>
public static class PromptServiceCollectionExtensions
{
    /// <summary>Loads the configured prompts immediately and registers their text as a singleton <see cref="IPromptProvider"/>.</summary>
    /// <param name="services">The application's service collection.</param>
    /// <param name="configure">The callback that adds prompt files or embedded resources to load.</param>
    /// <param name="contentRootPath">The base path for relative files. Defaults to <see cref="AppContext.BaseDirectory"/>.</param>
    /// <returns>The service collection, for chaining registrations.</returns>
    /// <exception cref="InvalidOperationException">A prompt provider is already registered, or a prompt key was registered twice.</exception>
    /// <exception cref="IOException">A prompt file, directory, or embedded resource is missing or could not be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Reading a prompt file was denied.</exception>
    public static IServiceCollection AddPrompts(
        this IServiceCollection services,
        Action<PromptBuilder> configure,
        string? contentRootPath = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPromptProvider) && !descriptor.IsKeyedService))
        {
            throw new InvalidOperationException("A prompt provider is already registered. Register all prompts in one AddPrompts call.");
        }

        var builder = new PromptBuilder(contentRootPath is null ? AppContext.BaseDirectory : Path.GetFullPath(contentRootPath));
        configure(builder);
        return services.AddSingleton(builder.Load());
    }
}
