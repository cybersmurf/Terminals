using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Terminals.Configuration;
using Terminals.Data.Credentials;
using Terminals.Data.Interfaces;

namespace Terminals.Data
{
    /// <summary>
    /// What to do with favorite, which already exists in the target store (by name).
    /// </summary>
    internal enum DuplicateFavorites
    {
        /// <summary>
        /// Keep the target favorite unchanged.
        /// </summary>
        Skip,

        /// <summary>
        /// Replace properties of the target favorite by the copied one.
        /// </summary>
        Overwrite,

        /// <summary>
        /// Add the copied favorite under new unique name.
        /// </summary>
        Rename
    }

    internal class PersistenceCopyOptions
    {
        /// <summary>
        /// Gets or sets flag, if also the stored credential sets should be copied. True by default.
        /// Favorites referencing not copied credential set are copied without the reference.
        /// </summary>
        internal bool CopyCredentials { get; set; } = true;

        internal DuplicateFavorites Duplicates { get; set; } = DuplicateFavorites.Skip;
    }

    internal class PersistenceCopyResult
    {
        internal int FavoritesCopied { get; set; }

        internal int FavoritesSkipped { get; set; }

        internal int FavoritesInvalid { get; set; }

        internal int GroupsCreated { get; set; }

        internal int CredentialsCopied { get; set; }

        internal int CredentialsSkipped { get; set; }

        public override string ToString()
        {
            return string.Format("Favorites copied: {0}, skipped: {1}, invalid: {2}\r\nGroups created: {3}\r\n" +
                "Credentials copied: {4}, skipped: {5}", this.FavoritesCopied, this.FavoritesSkipped,
                this.FavoritesInvalid, this.GroupsCreated, this.CredentialsCopied, this.CredentialsSkipped);
        }
    }

    /// <summary>
    /// Copies favorites including their groups, stored credentials and icons from one store to another,
    /// e.g. from file to database or between databases of different type. Only the public persistence
    /// interfaces are used, so it works with any persistence. Passwords are decrypted by the source
    /// and encrypted again by the target security, because each store may use another key.
    /// History isn't copied.
    /// </summary>
    internal class PersistenceCopy
    {
        private const string COPY_SUFFIX = "_(copy)";

        private readonly IPersistence source;

        private readonly IPersistence target;

        private readonly FavoriteIcons favoriteIcons;

        private readonly PersistenceCopyOptions options;

        private readonly Dictionary<Guid, Guid> credentialsMap = new Dictionary<Guid, Guid>();

        private readonly Dictionary<string, IGroup> groupsMap = new Dictionary<string, IGroup>(StringComparer.CurrentCultureIgnoreCase);

        private PersistenceCopyResult result;

        internal PersistenceCopy(IPersistence source, IPersistence target, FavoriteIcons favoriteIcons,
            PersistenceCopyOptions options)
        {
            this.source = source;
            this.target = target;
            this.favoriteIcons = favoriteIcons;
            this.options = options;
        }

        internal PersistenceCopyResult Run()
        {
            this.result = new PersistenceCopyResult();
            this.credentialsMap.Clear();
            this.groupsMap.Clear();
            // file persistence saves the file only once at the end, database refresh doesn't run meanwhile
            this.target.StartDelayedUpdate();

            try
            {
                if (this.options.CopyCredentials)
                    this.CopyCredentials();

                this.CopyGroups();
                this.CopyFavorites();
            }
            finally
            {
                this.target.SaveAndFinishDelayedUpdate();
            }

            return this.result;
        }

        private void CopyCredentials()
        {
            foreach (ICredentialSet credential in this.source.Credentials.ToList())
            {
                ICredentialSet existing = this.target.Credentials[credential.Name];
                if (existing != null)
                {
                    // keep the target values, the favorites use the same named set
                    this.credentialsMap[credential.Id] = existing.Id;
                    this.result.CredentialsSkipped++;
                    continue;
                }

                ICredentialSet copy = this.target.Factory.CreateCredentialSet();
                copy.Name = credential.Name;
                this.CopyCredentialValues(credential, copy);
                this.target.Credentials.Add(copy);
                this.credentialsMap[credential.Id] = copy.Id;
                this.result.CredentialsCopied++;
            }
        }

        private void CopyGroups()
        {
            // parents first, because their children reference them
            List<IGroup> sourceGroups = this.source.Groups.OrderBy(GetDepth)
                .ThenBy(group => group.Name)
                .ToList();

            foreach (IGroup group in sourceGroups)
            {
                // group names are unique in the store, so existing group is used wherever it is
                IGroup existing = this.target.Groups[group.Name];
                if (existing != null)
                {
                    this.groupsMap[group.Name] = existing;
                    continue;
                }

                IGroup copy = this.target.Factory.CreateGroup(group.Name);
                if (group.Parent != null && this.groupsMap.ContainsKey(group.Parent.Name))
                    copy.Parent = this.groupsMap[group.Parent.Name];

                this.target.Groups.Add(copy);
                this.groupsMap[group.Name] = copy;
                this.result.GroupsCreated++;
            }
        }

        private static int GetDepth(IGroup group)
        {
            int depth = 0;
            // limit protects against wrong data with cycle
            for (IGroup parent = group.Parent; parent != null && depth < 100; parent = parent.Parent)
            {
                depth++;
            }

            return depth;
        }

        private void CopyFavorites()
        {
            IDataValidator validator = this.target.Factory.CreateValidator();
            List<IFavorite> sourceFavorites = this.source.Favorites.OrderBy(favorite => favorite.Name).ToList();

            foreach (IFavorite favorite in sourceFavorites)
            {
                this.CopyFavorite(favorite, validator);
            }
        }

        private void CopyFavorite(IFavorite favorite, IDataValidator validator)
        {
            IFavorite existing = this.target.Favorites[favorite.Name];
            if (existing != null && this.options.Duplicates == DuplicateFavorites.Skip)
            {
                this.result.FavoritesSkipped++;
                return;
            }

            bool overwrite = existing != null && this.options.Duplicates == DuplicateFavorites.Overwrite;
            IFavorite copy = overwrite ? existing : this.target.Factory.CreateFavorite();
            this.CopyProperties(favorite, copy);

            if (existing != null && !overwrite)
                copy.Name = this.CreateUniqueName(favorite.Name);

            if (!validator.Validate(copy).Empty)
            {
                Logging.Warn(string.Format("Favorite '{0}' wasn't copied, because it isn't valid in the target store.",
                    favorite.Name));
                this.result.FavoritesInvalid++;
                return;
            }

            List<IGroup> groups = this.FindTargetGroups(favorite);
            if (overwrite)
            {
                this.target.Favorites.UpdateFavorite(copy, groups);
            }
            else
            {
                this.target.Favorites.Add(copy);
                foreach (IGroup group in groups)
                {
                    this.target.Groups.AddFavorite(group, copy);
                }
            }

            this.result.FavoritesCopied++;
        }

        private string CreateUniqueName(string name)
        {
            string newName = name + COPY_SUFFIX;
            for (int index = 2; this.target.Favorites[newName] != null; index++)
            {
                newName = name + COPY_SUFFIX + index;
            }

            return newName;
        }

        private List<IGroup> FindTargetGroups(IFavorite favorite)
        {
            return favorite.Groups.Where(group => this.groupsMap.ContainsKey(group.Name))
                .Select(group => this.groupsMap[group.Name])
                .ToList();
        }

        private void CopyProperties(IFavorite favorite, IFavorite copy)
        {
            copy.Name = favorite.Name;
            copy.ServerName = favorite.ServerName;
            copy.NewWindow = favorite.NewWindow;
            copy.DesktopShare = favorite.DesktopShare;
            copy.Notes = favorite.Notes;
            copy.ChangeProtocol(favorite.Protocol, favorite.ProtocolProperties.Copy());
            // port is reset by change of the protocol
            copy.Port = favorite.Port;
            this.CopyProtocolCredentials(favorite.ProtocolProperties, copy.ProtocolProperties);
            CopyDisplay(favorite.Display, copy.Display);
            CopyExecute(favorite.ExecuteBeforeConnect, copy.ExecuteBeforeConnect);
            this.CopySecurity(favorite.Security, copy.Security);
            this.CopyIcon(favorite, copy);
        }

        private void CopyProtocolCredentials(ProtocolOptions sourceOptions, ProtocolOptions targetOptions)
        {
            var sourceCredentials = sourceOptions as IContainsCredentials;
            var targetCredentials = targetOptions as IContainsCredentials;
            if (sourceCredentials != null && targetCredentials != null)
                this.CopyCredentialValues(sourceCredentials.GetSecurity(), targetCredentials.GetSecurity());
        }

        private static void CopyDisplay(IDisplayOptions sourceDisplay, IDisplayOptions targetDisplay)
        {
            targetDisplay.Height = sourceDisplay.Height;
            targetDisplay.Width = sourceDisplay.Width;
            targetDisplay.DesktopSize = sourceDisplay.DesktopSize;
            targetDisplay.Colors = sourceDisplay.Colors;
        }

        private static void CopyExecute(IBeforeConnectExecuteOptions sourceExecute, IBeforeConnectExecuteOptions targetExecute)
        {
            targetExecute.Execute = sourceExecute.Execute;
            targetExecute.Command = sourceExecute.Command;
            targetExecute.CommandArguments = sourceExecute.CommandArguments;
            targetExecute.InitialDirectory = sourceExecute.InitialDirectory;
            targetExecute.WaitForExit = sourceExecute.WaitForExit;
        }

        private void CopySecurity(ISecurityOptions sourceSecurity, ISecurityOptions targetSecurity)
        {
            Guid credential;
            targetSecurity.Credential = this.credentialsMap.TryGetValue(sourceSecurity.Credential, out credential)
                ? credential
                : Guid.Empty;
            this.CopyCredentialValues(sourceSecurity, targetSecurity);
        }

        private void CopyCredentialValues(ICredentialBase sourceCredential, ICredentialBase targetCredential)
        {
            var decrypted = new GuardedCredential(sourceCredential, this.source.Security);
            var encrypted = new GuardedCredential(targetCredential, this.target.Security);
            encrypted.UserName = decrypted.UserName;
            encrypted.Domain = decrypted.Domain;
            encrypted.Password = decrypted.Password;
        }

        private void CopyIcon(IFavorite favorite, IFavorite copy)
        {
            try
            {
                Image icon = this.source.Favorites.LoadFavoriteIcon(favorite);
                if (icon == null || this.favoriteIcons.IsDefaultProtocolImage(icon))
                    return;

                // both stores accept icon by file, file store keeps the file in thumbs directory
                string iconFile = SaveIconToThumbs(icon);
                this.target.Favorites.UpdateFavoriteIcon(copy, iconFile);
            }
            catch (Exception exception)
            {
                Logging.Error(string.Format("Unable to copy icon of favorite '{0}'.", favorite.Name), exception);
            }
        }

        private static string SaveIconToThumbs(Image icon)
        {
            string directory = FileLocations.ThumbsDirectoryFullPath;
            Directory.CreateDirectory(directory);
            string iconFile = Path.Combine(directory, "Copied_" + Guid.NewGuid().ToString("N") + ".png");
            using (var copy = new Bitmap(icon))
            {
                copy.Save(iconFile, ImageFormat.Png);
            }

            return iconFile;
        }
    }
}
