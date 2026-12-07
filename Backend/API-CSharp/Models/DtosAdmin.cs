using System.ComponentModel.DataAnnotations;

namespace MediCentralAPI.Models;

// ---- Pacientes y personal médico 

public class PacienteActualizar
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
    public bool Activo { get; set; } = true;
}

public class PersonalMedicoActualizar
{
    [Required, StringLength(100)] public string Nombres { get; set; } = "";
    [Required, StringLength(100)] public string Apellidos { get; set; } = "";
    [Required, StringLength(30)] public string NumeroIdentificacion { get; set; } = "";
    [Required] public DateTime FechaNacimiento { get; set; }
    [Required, StringLength(20)] public string Sexo { get; set; } = "";
    [Required] public int IdTipoIdentificacion { get; set; }
    public int? IdEstadoCivil { get; set; }
    [Required, StringLength(20)] public string NumeroRegistro { get; set; } = "";
    public List<int>? IdEspecialidades { get; set; }
    public bool Activo { get; set; } = true;
}

// ---- Centros, sedes, consultorios y especialidades 

public class CentroMedicoCrear
{
    [Required, StringLength(150)] public string Nombre { get; set; } = "";
    [StringLength(150)] public string? RazonSocial { get; set; }
    [Required, RegularExpression(@"^\d{14}$", ErrorMessage = "El RTN debe tener exactamente 14 dígitos numéricos.")]
    public string Rtn { get; set; } = "";
    [StringLength(20)] public string? Telefono { get; set; }
    [EmailAddress, StringLength(120)] public string? Correo { get; set; }
    [Required] public int IdTipoCentroMedico { get; set; }
}

public class CentroMedicoActualizar : CentroMedicoCrear
{
    public bool Activo { get; set; } = true;
}

public class SedeCrear
{
    [Required] public int IdCentroMedico { get; set; }
    [Required, StringLength(120)] public string Nombre { get; set; } = "";
    [Required, StringLength(200)] public string Direccion { get; set; } = "";
    [StringLength(20)] public string? Telefono { get; set; }
    [EmailAddress, StringLength(120)] public string? Correo { get; set; }
    [Required] public int IdMunicipio { get; set; }
}

public class SedeActualizar
{
    [Required, StringLength(120)] public string Nombre { get; set; } = "";
    [Required, StringLength(200)] public string Direccion { get; set; } = "";
    [StringLength(20)] public string? Telefono { get; set; }
    [EmailAddress, StringLength(120)] public string? Correo { get; set; }
    [Required] public int IdMunicipio { get; set; }
    public bool Activo { get; set; } = true;
}

public class ConsultorioCrear
{
    [Required] public int IdSede { get; set; }
    [Required, StringLength(10)] public string NumeroConsultorio { get; set; } = "";
    [StringLength(10)] public string? Piso { get; set; }
}

public class ConsultorioActualizar
{
    [Required, StringLength(10)] public string NumeroConsultorio { get; set; } = "";
    [StringLength(10)] public string? Piso { get; set; }
    public bool Activo { get; set; } = true;
}

public class EspecialidadCrear
{
    [Required, StringLength(100)] public string NombreEspecialidad { get; set; } = "";
    [StringLength(300)] public string? Descripcion { get; set; }
}

public class EspecialidadActualizar : EspecialidadCrear
{
    public bool Activo { get; set; } = true;
}

// ---- Usuarios y citas

public class UsuarioActualizar
{
    [Required] public int IdRol { get; set; }
    public bool Activo { get; set; } = true;
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña nueva debe tener mínimo 8 caracteres.")]
    public string? NuevaContrasena { get; set; }
    public bool Desbloquear { get; set; }
}

public class CitaReprogramar
{
    [Required] public DateTime FechaHora { get; set; }
    public int? IdDoctor { get; set; }
    public int? IdConsultorio { get; set; }
}

// ---- Horarios de doctores 

public class HorarioDoctorGuardar
{
    [Range(1, 7, ErrorMessage = "El día de la semana debe estar entre 1 (lunes) y 7 (domingo).")]
    public int DiaSemana { get; set; }
    [Required] public string HoraInicio { get; set; } = "";
    [Required] public string HoraFin { get; set; } = "";
}

public class HorarioDoctorActualizar : HorarioDoctorGuardar
{
    public bool Activo { get; set; } = true;
}
