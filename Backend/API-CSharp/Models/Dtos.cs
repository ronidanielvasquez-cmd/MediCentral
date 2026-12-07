using System.ComponentModel.DataAnnotations;

namespace MediCentralAPI.Models;

public class PacienteCrear
{
    [Required, StringLength(100)] public string Nombres { get; set; } = "";
    [Required, StringLength(100)] public string Apellidos { get; set; } = "";
    [Required, StringLength(30)] public string NumeroIdentificacion { get; set; } = "";
    [Required] public DateTime FechaNacimiento { get; set; }
    [Required, StringLength(20)] public string Sexo { get; set; } = "";
    [Required] public int IdTipoIdentificacion { get; set; }
    public int? IdEstadoCivil { get; set; }
    [StringLength(20)] public string? Telefono { get; set; }
    [EmailAddress, StringLength(120)] public string? Correo { get; set; }
    public int? IdMunicipio { get; set; }
    [StringLength(250)] public string? DireccionExacta { get; set; }
    [StringLength(250)] public string? Observaciones { get; set; }
}

public class CitaCrear
{
    [Required] public int IdPaciente { get; set; }
    [Required] public int IdDoctor { get; set; }
    [Required] public int IdConsultorio { get; set; }
    [Required] public int IdTipoCita { get; set; }
    [Required] public DateTime FechaHora { get; set; }
}

public class CitaCambiarEstado
{
    [Required] public int IdEstadoCita { get; set; }
}

public class PersonalMedicoCrear
{
    [Required] public string Tipo { get; set; } = "";
    [Required, StringLength(100)] public string Nombres { get; set; } = "";
    [Required, StringLength(100)] public string Apellidos { get; set; } = "";
    [Required, StringLength(30)] public string NumeroIdentificacion { get; set; } = "";
    [Required] public DateTime FechaNacimiento { get; set; }
    [Required, StringLength(20)] public string Sexo { get; set; } = "";
    [Required] public int IdTipoIdentificacion { get; set; }
    public int? IdEstadoCivil { get; set; }
    [Required, StringLength(20)] public string NumeroRegistro { get; set; } = "";
    public List<int>? IdEspecialidades { get; set; }
}

public class LoginRequest
{
    [Required(ErrorMessage = "El usuario es obligatorio.")] public string NombreUsuario { get; set; } = "";
    [Required(ErrorMessage = "La contraseña es obligatoria.")] public string Contrasena { get; set; } = "";
}

public class UsuarioCrear
{
    [Required] public int IdPersona { get; set; }
    [Required] public int IdRol { get; set; }
    [Required, StringLength(50, MinimumLength = 4, ErrorMessage = "El nombre de usuario debe tener entre 4 y 50 caracteres.")]
    public string NombreUsuario { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña debe tener mínimo 8 caracteres.")]
    public string Contrasena { get; set; } = "";
}

public class CambiarContrasena
{
    [Required(ErrorMessage = "La contraseña actual es obligatoria.")] public string ContrasenaActual { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña nueva debe tener mínimo 8 caracteres.")]
    public string ContrasenaNueva { get; set; } = "";
}
