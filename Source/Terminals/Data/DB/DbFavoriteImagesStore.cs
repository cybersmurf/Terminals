using System.Data.Common;
using Terminals.Data.Sql;

namespace Terminals.Data.DB
{
    /// <summary>
    /// Loads and stores favorite icons in the database. Icons are loaded on demand.
    /// </summary>
    internal class DbFavoriteImagesStore
    {
        private const string SELECT_ICON = "SELECT [IconData] FROM [Favorites] WHERE [Id] = @Id";

        private const string UPDATE_ICON = "UPDATE [Favorites] SET [IconData] = @IconData WHERE [Id] = @Id";

        private readonly DataDispatcher dispatcher;

        private readonly FavoriteIcons favoriteIcons;

        private readonly SqlDatabase database;

        internal DbFavoriteImagesStore(DataDispatcher dispatcher, FavoriteIcons favoriteIcons, SqlDatabase database)
        {
            this.dispatcher = dispatcher;
            this.favoriteIcons = favoriteIcons;
            this.database = database;
        }

        internal void LoadImageFromDatabase(DbFavorite favorite)
        {
            try
            {
                this.TryLoadImageFromDatabase(favorite);
            }
            catch (DbException exception)
            {
                this.dispatcher.ReportActionError(() => this.LoadImageFromDatabase(favorite), favorite, exception,
                    "Unable to load favorite icon from database.\r\nDatabase connection lost.");
            }
        }

        private void TryLoadImageFromDatabase(DbFavorite favorite)
        {
            using (DbSession session = this.database.Open())
            {
                // missing favorite or icon results in default image, let fix it by next refresh
                byte[] imageData = session.QueryFirstOrDefault<byte[]>(SELECT_ICON, new { favorite.Id }) ??
                                   FavoriteIcons.EmptyImageData;
                this.AssignImageByLoadedData(favorite, imageData);
            }
        }

        private void AssignImageByLoadedData(DbFavorite favorite, byte[] imageData)
        {
            favorite.ToolBarIconImage = this.favoriteIcons.LoadImage(imageData, favorite);
        }

        /// <summary>
        /// Stores the icon of already stored favorite as part of the session,
        /// so the caller is responsible for the error handling.
        /// </summary>
        internal void UpdateImageInDatabase(DbFavorite favorite, DbSession session)
        {
            if (this.ShouldSaveIcon(favorite))
            {
                byte[] imageData = this.favoriteIcons.ImageToBinary(favorite.ToolBarIconImage);
                if (imageData.Length > 0)
                {
                    session.Execute(UPDATE_ICON, new { favorite.Id, IconData = imageData });
                }
            }
        }

        private bool ShouldSaveIcon(DbFavorite favorite)
        {
            return favorite.ToolBarIconImage != null &&
                   !this.favoriteIcons.IsDefaultProtocolImage(favorite.ToolBarIconImage);
        }

        public void AssingNewIcon(DbFavorite favorite, string imageFilePath)
        {
            favorite.ToolBarIconImage = this.favoriteIcons.LoadImage(imageFilePath, favorite);
        }
    }
}
