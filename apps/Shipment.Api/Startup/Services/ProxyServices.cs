using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

namespace Shipment.Api.Startup.Services;

/// <summary>
/// Behind a reverse proxy (Traefik in the cluster, TLS ended there): the scheme and the client address come from
/// X-Forwarded-Proto / X-Forwarded-For, but only from the networks listed in ForwardedHeaders__KnownNetworks__0, ...
/// (the cluster's pod network). Without the setting - locally, in the tests - nothing changes: the headers are not
/// trusted, so nobody can fake an address. With it, the session cookie is Secure (SameAsRequest sees https), the
/// redirects stay on https and the sign-in limit counts real clients.
/// </summary>
internal static class ProxyServices
{
    private const string Section = "ForwardedHeaders:KnownNetworks";

    extension(WebApplicationBuilder builder)
    {
        public void AddReverseProxy()
        {
            var networks = builder.Configuration.GetSection(Section).Get<string[]>() ?? [];
            builder.Services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
                foreach (var network in networks)
                    o.KnownIPNetworks.Add(IPNetwork.Parse(network));
                // Cloudflare -> Traefik -> host: the client is the first address not of a known network.
                o.ForwardLimit = null;
            });
        }
    }
}
