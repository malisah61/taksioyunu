namespace Taksi
{
    /// <summary>Kullanılan katmanlar (isimsiz kullanıcı katmanları; TagManager gerektirmez).</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int Minimap = 8;
        public const int Interior = 9;
        public const int Player = 10;

        public const int MainCameraMask = ~(1 << Minimap);   // iç mekan cam ardından görünür
        public const int CockpitCameraMask = ~(1 << Minimap);
        public const int MinimapMask = 1 << Minimap;
    }
}
