namespace MediCentralAPI.Models;

public class Expediente
{
    public ExpedientePaciente Paciente { get; set; } = new();
    public List<ExpedienteAlergia> Alergias { get; set; } = new();
    public List<ExpedienteAntecedente> Antecedentes { get; set; } = new();
    public List<ExpedienteConsulta> Consultas { get; set; } = new();
    public List<ExpedienteSignoVital> SignosVitales { get; set; } = new();
    public List<ExpedienteDiagnostico> Diagnosticos { get; set; } = new();
    public List<ExpedienteReceta> Recetas { get; set; } = new();
    public List<ExpedienteTratamiento> Tratamientos { get; set; } = new();
    public List<ExpedienteExamen> Examenes { get; set; } = new();
}

public class ExpedientePaciente
{
    public int IdPaciente { get; set; }
    public string NumeroExpediente { get; set; } = "";
    public string NombreCompleto { get; set; } = "";
    public string NumeroIdentificacion { get; set; } = "";
    public string? TipoIdentificacion { get; set; }
    public DateTime FechaNacimiento { get; set; }
    public int? Edad { get; set; }
    public string? Sexo { get; set; }
    public string? EstadoCivil { get; set; }
    public string? Telefono { get; set; }
    public string? Correo { get; set; }
    public DateTime FechaRegistro { get; set; }
    public string? Observaciones { get; set; }
}

public class ExpedienteAlergia
{
    public string NombreAlergia { get; set; } = "";
    public string? TipoAlergia { get; set; }
    public string? Gravedad { get; set; }
    public DateTime? FechaDeteccion { get; set; }
    public string? Observaciones { get; set; }
}

public class ExpedienteAntecedente
{
    public string? TipoAntecedente { get; set; }
    public string? Descripcion { get; set; }
}

public class ExpedienteConsulta
{
    public int IdConsulta { get; set; }
    public DateTime FechaHoraConsulta { get; set; }
    public string? Doctor { get; set; }
    public string? Motivo { get; set; }
    public string? Observaciones { get; set; }
}

public class ExpedienteSignoVital
{
    public DateTime Fecha { get; set; }
    public string? PresionArterial { get; set; }
    public decimal? TemperaturaC { get; set; }
    public int? FrecuenciaCardiacaPpm { get; set; }
    public decimal? PesoKg { get; set; }
    public decimal? EstaturaCm { get; set; }
}

public class ExpedienteDiagnostico
{
    public DateTime Fecha { get; set; }
    public string? CodigoDiagnostico { get; set; }
    public string? NombreDiagnostico { get; set; }
    public string? Observaciones { get; set; }
}

public class ExpedienteReceta
{
    public int IdReceta { get; set; }
    public DateTime FechaEmision { get; set; }
    public string? EstadoReceta { get; set; }
    public string? IndicacionesGenerales { get; set; }
    public string? NombreMedicamento { get; set; }
    public string? Concentracion { get; set; }
    public string? Dosis { get; set; }
    public string? Frecuencia { get; set; }
    public string? Duracion { get; set; }
    public int? Cantidad { get; set; }
    public string? UnidadMedida { get; set; }
    public string? Indicaciones { get; set; }
}

public class ExpedienteTratamiento
{
    public string? NombreTratamiento { get; set; }
    public string? EstadoTratamiento { get; set; }
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string? Descripcion { get; set; }
}

public class ExpedienteExamen
{
    public DateTime FechaSolicitud { get; set; }
    public string? NombreExamen { get; set; }
    public string? EstadoOrden { get; set; }
    public DateTime? FechaResultado { get; set; }
    public string? Resultado { get; set; }
    public string? UnidadMedida { get; set; }
    public string? RangoReferencia { get; set; }
}
