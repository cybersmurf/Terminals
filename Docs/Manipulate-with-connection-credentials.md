# How to manipulate with connection credentials
If you are connecting to many servers, it can help to don't type user name and password (credentials) every time you open a connection. For this reason, Terminals allow you to store user names and passwords.
* To define stored credentials you can open "Credential manager" window from "Tools" menu.
* Or if you are currenty editing connection, you can open Credential manager by click on icon close to the "Credential" combo box.

## Reuse stored credentials for more connections 
Stored credentials can be shared between connections. When opening a connection (which uses stored credentials), Terminals takes stored user name and password and uses them to open the session. To assign credential to a connection, open its properties and select one from "Credential" combox. If you later change assigned credential properties (eg. password), the newly set values will be applied to all related connections next time you try to connect. To remove stored credential in connection properties, select "(custom)" value in "Credential" combo box.

## Define custom connection credentials
Even if no stored credential is selected in connection properties, you can store user name and password by selecting "Save password" check box. In this case credentials aren't saved in credential manager and you can't share them across connections. User name and domain are always saved in connection settings.
There is also possibility to define default credentials. These are used always, when new connection is created and you don't type custom values for user name and domain. To define default credentials go to "Tools" > "Options" and fill text boxes under "Security" > "Default password".

## Passwords from external vaults
Instead of the password itself you can type a reference to a password stored in an external vault. Terminals obtain the password only when the connection is opened and never store it. The reference has format `vault:<provider>:<reference>`:
* `vault:wincred:<target>` - generic credential of the current user in Windows Credential Manager.
* `vault:bitwarden:<item id or name>` - Bitwarden CLI `bw`. Unlock the vault first by `bw unlock` and set the session key in the `BW_SESSION` environment variable.
* `vault:vaultwarden:<item id or name>` - self-hosted Vaultwarden (or Bitwarden) server through the same Bitwarden CLI `bw`. To use it together with Bitwarden cloud, set a separate CLI profile directory in the `VAULTWARDEN_APPDATA_DIR` environment variable. Connect the profile once by `bw config server https://<your server>`, then sign in by `bw login` and unlock it by `bw unlock` (with `BITWARDENCLI_APPDATA_DIR` set to the same directory in that console). Set the session key in `VAULTWARDEN_SESSION`; without a separate profile `BW_SESSION` is used too. If `VAULTWARDEN_SERVER` is set, Terminals check that the CLI profile is connected to this server before the first password is read.
* `vault:keepass:<group>/<entry>[#<attribute>]` - KeePass database (.kdbx) read by KeePassXC CLI `keepassxc-cli`, which has to be on the `PATH` (it is part of KeePassXC). Set the database file in the `KEEPASS_DATABASE` environment variable and optionally a key file in `KEEPASS_KEYFILE`. Terminals ask for the database password once and keep it in memory until they are closed; a database protected only by a key file is opened without asking. The attribute is `Password` by default, e.g. `vault:keepass:Servers/db01` or `vault:keepass:Servers/db01#UserName`.
* `vault:hashicorp:<path>#<field>` - HashiCorp Vault, server and token in `VAULT_ADDR` and `VAULT_TOKEN` environment variables.
* `vault:azurekeyvault:<vault name>/<secret name>` - Azure Key Vault, sign in by Azure CLI `az login` first.

If the password can't be obtained, the connection gets an empty password and the reason is written to the log.

## Protect my connections with master password
Because Terminals stores credentials on your disk, there is always possibility, that someone else can use your credentials. To improve the application security, you can define "master password" to protect your credentials at once. If this password is defined, you can't start Terminals application without it. To define this password go to "Tools" > "Options" and navigate to the "Security" > "Master password". You will be prompted to type the password twice. If confirmation doesn't match, you will be informed. Next time you Terminals application starts, you have to provide the master password. To remove the master password, go to the same dialog and use "Clear master password" button.