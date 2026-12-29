using System.Reflection;
using Okisioli.Teacups.Prompts;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Markdown prompts with the application's dependency injection container.</summary>
public static class PromptServiceCollectionExtensions
{
    /// <summary>Loads the configured prompts immediately and registers their text as a singleton <see cref="IPromptProvider"/>.</summary>
    /// <param name="services">The application's service collection.</param>
    /// <param name="configure">The callback that registers the embedded prompts to load.</param>
    /// <param name="assembly">The assembly containing the embedded prompts.</param>
    /// <returns>The service collection, for chaining registrations.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">A prompt provider is already registered, or a prompt key was registered twice.</exception>
    /// <exception cref="IOException">An embedded prompt is missing or could not be read.</exception>
    public static IServiceCollection AddPrompts(
        this IServiceCollection services,
        Action<PromptBuilder> configure,
        Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        ArgumentNullException.ThrowIfNull(assembly);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IPromptProvider) && !descriptor.IsKeyedService))
        {
            throw new InvalidOperationException("A prompt provider is already registered. Register all prompts in one AddPrompts call.");
        }

        var builder = new PromptBuilder(assembly);
        configure(builder);
        return services.AddSingleton(builder.Load());
    }
}
