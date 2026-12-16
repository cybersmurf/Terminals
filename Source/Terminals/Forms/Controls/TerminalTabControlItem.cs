using TabControl;
using Terminals.Connections;
using Terminals.Data;

namespace Terminals
{
    internal class TerminalTabControlItem : TabControlItem
    {
        /// <summary>
        /// Gets or sets the associated favorite.
        /// Not all tabs are using it, so it is optional.
        /// </summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public IConnection Connection { get; set; }

        /// <summary>
        /// Gets or sets the associated configured favorite.
        /// Not all tabs are using it, so it is optional.
        /// Differs from the original connection used to open the connection.
        /// </summary>
        public IFavorite Favorite
        {
            get
            {
                if (this.Connection == null)
                    return null;

                return this.Connection.Favorite;
            }
        }

        public IFavorite OriginFavorite
        {
            get
            {
                if (this.Connection == null)
                    return null;

                return this.Connection.OriginFavorite;
            }
        }

        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public override bool KeepVisibleWhenInactive
        {
            get
            {
                var keepRendering = this.Connection as IKeepRenderingWhenInactive;
                return keepRendering != null && keepRendering.KeepRenderingWhenInactive;
            }
        }

        public TerminalTabControlItem(string caption)
            : base(caption, null)
        {
        }
    }
}
