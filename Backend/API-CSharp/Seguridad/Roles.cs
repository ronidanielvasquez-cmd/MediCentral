namespace MediCentralAPI.Seguridad;

/// Nombres de rol tal como están en la tabla Rol. 
public static class Roles
{
    public const string Administrador = "Administrador";
    public const string Doctor = "Doctor";
    public const string Enfermero = "Enfermero";

    public const string AdminDoctor = Administrador + "," + Doctor;
    public const string AdminDoctorEnfermero = Administrador + "," + Doctor + "," + Enfermero;
}
