# Long TXT records in Microsoft DNS Server (WMI)

The provider uses the local Windows DNS Server tool `dnscmd.exe` for TXT values longer than 253 characters. Install the DNS Server management tools on the FuseCP Server host. The service account needs permission to run the tool and manage the zone.

Paste a DKIM public key as one line of unquoted ASCII text. The provider passes up to 252 characters per argument in a single add operation. The DNS server supplies the default TTL. Deletion requires the original value and segment boundaries.

To check the result, add a 412-character test value in a disposable zone. Query the authoritative server with `Resolve-DnsName -Type TXT`. Check for one answer with two strings of 252 and 160 characters. Join the strings without a separator and compare the result with the original value. Delete the test record and check that other TXT values at the same name remain.
