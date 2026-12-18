using Microsoft.AspNetCore.DataProtection;

namespace Shipment.Web.Startup.Services;

internal static class SessionKeyServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>
        /// Session cookies are encrypted with these keys: on a volume in the container (deploy.sh), so a redeploy keeps
        /// sessions.
        /// </summary>
        public void AddSessionKeys()
        {
            var dataProtection = builder
                .Services.AddDataProtection()
                .SetApplicationName("shipment");
            if (builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
                dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }
    }
}
