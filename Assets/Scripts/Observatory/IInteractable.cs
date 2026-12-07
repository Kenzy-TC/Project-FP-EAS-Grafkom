namespace SkywardObservatory
{
    /// <summary>[Tambahan] Antarmuka umum untuk semua objek yang bisa diinteraksi (tuas cuaca, teleskop,
    /// papan info, inti Orrery). PlayerInteraction mencari komponen yang mengimplementasikan ini.</summary>
    public interface IInteractable
    {
        string PromptMessage { get; }
        void Interact();
    }
}
