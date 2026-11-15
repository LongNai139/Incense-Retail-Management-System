namespace SV22T1080045.Shop.BusinessLayers.Interfaces
{
    public interface IStartupSeedService
    {
        void SeedStaffAccounts();
        void UpgradeLegacyPlaintextPasswords();
    }
}
