using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Terminals;
using Terminals.Common.Connections;
using Terminals.Plugins.Rdp;
using Terminals.Data;

namespace Tests.Connections
{
    [TestClass]
    public class RdpMultimonTests
    {
        [TestMethod]
        public void ToConfigFavorite_UseMultimon_IsConverted()
        {
            var options = new RdpOptions();
            options.UserInterface.UseMultimon = true;
            var configFavorite = new FavoriteConfigurationElement();

            new RdpOptionsConverter().ToConfigFavorite(CreateContext(options, configFavorite));

            Assert.IsTrue(configFavorite.UseMultimon);
        }

        [TestMethod]
        public void FromConfigFavorite_UseMultimon_IsConverted()
        {
            var options = new RdpOptions();
            var configFavorite = new FavoriteConfigurationElement { UseMultimon = true };

            new RdpOptionsConverter().FromConfigFavorite(CreateContext(options, configFavorite));

            Assert.IsTrue(options.UserInterface.UseMultimon);
        }

        [TestMethod]
        public void Copy_KeepsUseMultimon()
        {
            var options = new RdpOptions();
            options.UserInterface.UseMultimon = true;
            var copy = (RdpOptions)options.Copy();
            Assert.IsTrue(copy.UserInterface.UseMultimon);
        }

        private static OptionsConversionContext CreateContext(RdpOptions options, FavoriteConfigurationElement configFavorite)
        {
            var favorite = new Mock<IFavorite>();
            favorite.Setup(f => f.ProtocolProperties).Returns(options);
            return new OptionsConversionContext(new Mock<IGuardedCredentialFactory> { DefaultValue = DefaultValue.Mock }.Object, favorite.Object, configFavorite);
        }
    }
}
