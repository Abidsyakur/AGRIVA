namespace AGRIVA.Models
{
    /// <summary>Identitas pengguna; kredensial disimpan terpisah di tb_kredensial.</summary>
    public class Pengguna
    {
        public int IdPengguna { get; set; }
        public string NamaLengkap { get; set; }
        public string Username { get; set; }
        public string PasswordHash { get; set; }
        public string Salt { get; set; }
        public int Iterasi { get; set; }
        public string TanggalUbahKredensial { get; set; }
        public string Peran { get; set; }
        public int IdRole { get; set; }
        public int IsAktif { get; set; }
    }
}
