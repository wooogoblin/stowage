using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Stowage.Service.Tests.Api {
    public static class ServiceCollectionTestExtensions {
        public static void RemoveImplementation<TService>(this IServiceCollection services, Type implementationType) {
            ServiceDescriptor descriptor = services.Single(
                d => d.ServiceType == typeof(TService) && d.ImplementationType == implementationType);
            services.Remove(descriptor);
        }
    }
}
