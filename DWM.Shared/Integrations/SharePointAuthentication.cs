using Microsoft.Identity.Client;

namespace DWM.Shared.Integrations;

public sealed record SharePointConnectionSettings(string TenantId,string ClientId,string SiteUrl,string HomeAccountId="")
{
    public void Validate()
    {
        if(!Guid.TryParse(TenantId,out _)||!Guid.TryParse(ClientId,out _))throw new ArgumentException("Enter the Microsoft Entra tenant and public-client application IDs as GUIDs.");
        SharePointWorkProvider.ValidateSiteUrl(SiteUrl);
    }
}
public interface ISharePointTokenSource
{
    SharePointConnectionSettings Settings {get;}
    Task<string> GetTokenAsync(bool interactive,CancellationToken ct);
}

/// <summary>MSAL handles PKCE, state, refresh and the system-browser loopback callback. No client secret.</summary>
public sealed class SharePointTokenSource : ISharePointTokenSource
{
    public SharePointConnectionSettings Settings {get;private set;}
    public static readonly string[] Scopes=["https://graph.microsoft.com/User.Read","https://graph.microsoft.com/Sites.Selected"];
    private readonly IPublicClientApplication client;
    private readonly SemaphoreSlim gate=new(1,1);
    public SharePointTokenSource(ISecretStore secrets,string key,SharePointConnectionSettings settings)
    {
        settings.Validate();Settings=settings;
        client=PublicClientApplicationBuilder.Create(settings.ClientId)
            .WithAuthority(AzureCloudInstance.AzurePublic,settings.TenantId)
            .WithRedirectUri("http://localhost").Build();
        client.UserTokenCache.SetBeforeAccess(args=>
        {
            var cached=secrets.Read(key+"/msal");
            if(cached!=null)args.TokenCache.DeserializeMsalV3(Convert.FromBase64String(cached),shouldClearExistingCache:true);
        });
        client.UserTokenCache.SetAfterAccess(args=>
        {
            if(args.HasStateChanged)secrets.Write(key+"/msal",Convert.ToBase64String(args.TokenCache.SerializeMsalV3()));
        });
    }
    public async Task<string> GetTokenAsync(bool interactive,CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            AuthenticationResult result;
            if(interactive)
                result=await client.AcquireTokenInteractive(Scopes).WithUseEmbeddedWebView(false).WithPrompt(Prompt.SelectAccount).ExecuteAsync(ct);
            else
            {
                var accounts=(await client.GetAccountsAsync()).ToArray();
                var account=accounts.SingleOrDefault(a=>a.HomeAccountId.Identifier==Settings.HomeAccountId);
                if(account==null)throw new ProviderException("SharePoint needs authorization. Use Reconnect to sign in.");
                result=await client.AcquireTokenSilent(Scopes,account).ExecuteAsync(ct);
            }
            Settings=Settings with{HomeAccountId=result.Account.HomeAccountId.Identifier};
            return result.AccessToken;
        }
        catch(MsalUiRequiredException){throw new ProviderException("SharePoint authorization expired or requires consent. Use Reconnect.");}
        catch(MsalException e){throw new ProviderException("Microsoft sign-in failed ("+e.ErrorCode+"). Check the tenant, desktop registration and selected-site grant.");}
        finally{gate.Release();}
    }
}
