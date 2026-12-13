using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;

namespace Pantheon.Data.Identity
{
    /// <summary>
    /// Registers Entity Framework Core stores for an ASP.NET Core Identity user.
    /// </summary>
    /// <typeparam name="TUser">The application user type.</typeparam>
    /// <typeparam name="TDbContext">The Identity DbContext type.</typeparam>
    public sealed class IdentityEntityFrameworkModule<TUser, TDbContext> :
        IModule<ModularWebApplication, ModularWebApplicationBuilder>
        where TUser : class
        where TDbContext : DbContext
    {
        /// <inheritdoc />
        public Type[] Dependencies => [typeof(IdentityModule<TUser>)];

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var identityBuilder = new IdentityBuilder(typeof(TUser), builder.Services);
            identityBuilder.AddEntityFrameworkStores<TDbContext>();
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
            ArgumentNullException.ThrowIfNull(app);
        }
    }
}
