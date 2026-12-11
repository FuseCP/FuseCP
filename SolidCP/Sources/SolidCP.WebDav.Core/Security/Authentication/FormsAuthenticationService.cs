using System;
using System.DirectoryServices.AccountManagement;
using System.DirectoryServices.Protocols;
using System.Net;
using System.Threading;
using System.Web;
using System.Web.Script.Serialization;
using System.Web.Security;
using SolidCP.EnterpriseServer.Base.HostedSolution;
using SolidCP.Server.Utils;
using SolidCP.WebDav.Core.Config;
using SolidCP.WebDav.Core.Interfaces.Security;
using SolidCP.WebDav.Core.Security.Authentication.Principals;
using SolidCP.WebDav.Core.Security.Cryptography;
using SolidCP.WebDav.Core.Scp.Framework;

namespace SolidCP.WebDav.Core.Security.Authentication
{
    public class FormsAuthenticationService : IAuthenticationService
    {
        private readonly ICryptography _cryptography;
        private readonly PrincipalContext _principalContext;

        public FormsAuthenticationService(ICryptography cryptography)
        {
            Log.WriteStart("FormsAuthenticationService");

            _cryptography = cryptography;

            try
            {
                var config = WebDavAppConfigManager.Instance;

                _principalContext = string.IsNullOrEmpty(config.LdapUser)
                    ? new PrincipalContext(ContextType.Domain, config.UserDomain)
                    : new PrincipalContext(ContextType.Domain, config.UserDomain, config.LdapUser, _cryptography.Decrypt(config.LdapPassword));
            }
            catch (Exception ex)
            {

                Log.WriteError(ex);
            }
            

            Log.WriteEnd("FormsAuthenticationService");
        }

        public ScpPrincipal LogIn(string login, string password)
        {
            Log.WriteStart("Login");

            if (ValidateAuthenticationData(login, password) == false)
            {
                return null;
            }

            var principal = new ScpPrincipal(login);
            
            var exchangeAccount = SCP.Services.ExchangeServer.GetAccountByAccountNameWithoutItemId(login);
            var organization = SCP.Services.Organizations.GetOrganization(exchangeAccount.ItemId);

            principal.AccountId = exchangeAccount.AccountId;
            principal.ItemId = exchangeAccount.ItemId;
            principal.OrganizationId = organization.OrganizationId;
            principal.DisplayName = exchangeAccount.DisplayName;
            principal.AccountName = exchangeAccount.AccountName;
            principal.EncryptedPassword = _cryptography.Encrypt(password);

            if (HttpContext.Current != null)
            {
                HttpContext.Current.User = principal;
            }

            Thread.CurrentPrincipal = principal;

            Log.WriteEnd("Login");

            return principal;
        }

        public void CreateAuthenticationTicket(ScpPrincipal principal)
        {
            var serializer = new JavaScriptSerializer();
            string userData = serializer.Serialize(principal);

            var authTicket = new FormsAuthenticationTicket(1, principal.Identity.Name, DateTime.Now, DateTime.Now.Add(FormsAuthentication.Timeout),
                FormsAuthentication.SlidingExpiration, userData);

            var encTicket = FormsAuthentication.Encrypt(authTicket);

            var cookie = new HttpCookie(FormsAuthentication.FormsCookieName, encTicket);

            if (FormsAuthentication.SlidingExpiration)
            {
                cookie.Expires = authTicket.Expiration;
            }

            HttpContext.Current.Response.Cookies.Add(cookie);
        }

        public void LogOut()
        {
            FormsAuthentication.SignOut();
        }

        public bool ValidateAuthenticationData(string login, string password)
        {
            Log.WriteStart("ValidateAuthenticationData");

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
            {
                return false;
            }

            var user = UserPrincipal.FindByIdentity(_principalContext, IdentityType.UserPrincipalName, login);

            if (user == null)
            {
                Log.WriteWarning("ValidateAuthenticationData: user with UPN '{0}' not found in AD (missing read permission on organization OU?)", login);
                return false;
            }

            var config = WebDavAppConfigManager.Instance;

            // ValidateCredentials passes no explicit domain, so it fails on non-domain-joined hosts (ldapUser set)
            var isValid = string.IsNullOrEmpty(config.LdapUser)
                ? _principalContext.ValidateCredentials(login, password)
                : BindLdap(config.UserDomain, user.SamAccountName, password);

            if (!isValid)
            {
                Log.WriteWarning("ValidateAuthenticationData: credentials rejected for '{0}' (sAMAccountName '{1}', enabled {2}, locked {3})",
                    login, user.SamAccountName, user.Enabled, user.IsAccountLockedOut());
                return false;
            }

            Log.WriteEnd("ValidateAuthenticationData");

            return true;
        }

        private static bool BindLdap(string domain, string samAccountName, string password)
        {
            const int LdapInvalidCredentials = 49;

            using (var connection = new LdapConnection(domain))
            {
                connection.AuthType = AuthType.Negotiate;
                connection.SessionOptions.Signing = true;
                connection.SessionOptions.Sealing = true;

                try
                {
                    connection.Bind(new NetworkCredential(samAccountName, password, domain));
                    return true;
                }
                catch (LdapException ex) when (ex.ErrorCode == LdapInvalidCredentials)
                {
                    return false;
                }
            }
        }
    }
}
