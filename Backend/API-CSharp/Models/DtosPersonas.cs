using System.ComponentModel.DataAnnotations;

namespace MediCentralAPI.Models;

// ---- Personas, teléfonos, correos y direcciones (api/personas) ----

public class PersonaEditar
{
    [Required, StringLength(100)] public string Nombres { get; set; } = "";
    [Required, StringLength(100)] public string Apellidos { get; set; } = "";
    [Required, StringLength(30)] public string NumeroIdentificacion { get; set; } = "";
    [Required] public DateTime FechaNacimiento { get; set; }
    [Required, RegularExpression("^(Masculino|Femenino|Otro)$", ErrorMessage = "El sexo debe ser Masculino, Femenino u Otro.")]
    public string Sexo { get; set; } = "";
    [Required] public int IdTipoIdentificacion { get; set; }
    public int? IdEstadoCivil { get; set; }
    public bool Activo { get; set; } = true;
}

public class TelefonoGuardar
{
    // La base solo acepta dígitos, '+', espacios y '-' (CK_TelefonoPersona_numeroTelefono).
    [Required, StringLength(20), RegularExpression(@"^[0-9+ \-]+$", ErrorMessage = "El teléfono solo puede tener números, espacios, + y -.")]
    public string NumeroTelefono { get; set; } = "";
    [RegularExpression("^(Móvil|Casa|Trabajo|Otro)$", ErrorMessage = "El tipo de teléfono debe ser Móvil, Casa, Trabajo u Otro.")]
    public string? TipoTelefono { get; set; } = "Móvil";
    public bool Principal { get; set; }
}

public class CorreoGuardar
{
    [Required, EmailAddress, StringLength(120)] public string Correo { get; set; } = "";
    public bool Principal { get; set; }
}

public class DireccionGuardar
{
    [Required] public int IdMunicipio { get; set; }
    [Required, StringLength(250)] public string DireccionExacta { get; set; } = "";
    [StringLength(200)] public string? Referencia { get; set; }
    [RegularExpression("^(Residencia|Trabajo|Otra)$", ErrorMessage = "El tipo de dirección debe ser Residencia, Trabajo u Otra.")]
    public string? TipoDireccion { get; set; } = "Residencia";
    public bool Principal { get; set; }
}
