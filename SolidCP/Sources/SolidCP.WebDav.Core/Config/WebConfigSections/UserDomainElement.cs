using System.Configuration;

namespace SolidCP.WebDav.Core.Config.WebConfigSections
{
    public class UserDomainElement : ConfigurationElement
    {
        private const string ValueKey = "value";
        private const string LdapUserKey = "ldapUser";
        private const string LdapPasswordKey = "ldapPassword";

        [ConfigurationProperty(ValueKey, IsKey = true, IsRequired = true)]
        public string Value
        {
            get { return (string) this[ValueKey]; }
            set { this[ValueKey] = value; }
        }

        // Needed when the portal host is not domain-joined (app pool identity cannot bind to AD)
        [ConfigurationProperty(LdapUserKey, IsRequired = false)]
        public string LdapUser
        {
            get { return (string) this[LdapUserKey]; }
            set { this[LdapUserKey] = value; }
        }

        [ConfigurationProperty(LdapPasswordKey, IsRequired = false)]
        public string LdapPassword
        {
            get { return (string) this[LdapPasswordKey]; }
            set { this[LdapPasswordKey] = value; }
        }
    }
}