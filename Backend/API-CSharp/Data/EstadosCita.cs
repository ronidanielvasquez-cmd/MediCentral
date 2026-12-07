namespace MediCentralAPI.Data;

// Único lugar donde la API decide qué estados de cita ya "no están vigentes".
// Se identifican por NOMBRE (UQ_EstadoCita_nombreEstado) y no por id, así que no dependen del orden
// en que se cargaron los datos de prueba. Si agregan un estado final nuevo, se agrega aquí y listo.
public static class EstadosCita
{
    // Estados finales: la cita ya ocurrió, se canceló o se anuló.
    private static readonly string[] Finales =
    {
        "Atendida", "Cancelada por paciente", "Cancelada por centro", "No asistió",
        "Rechazada", "Finalizada", "Anulada",
    };

    // Fragmento SQL para usar dentro de un WHERE sobre la tabla Cita (alias c por defecto).
    // Ejemplo:  $"... WHERE c.idConsultorio = @id AND c.fechaHora > GETDATE() AND {EstadosCita.SqlVigente()}"
    public static string SqlVigente(string alias = "c") =>
        $"{alias}.idEstadoCita NOT IN (SELECT idEstadoCita FROM EstadoCita WHERE nombreEstado IN ({string.Join(", ", Finales.Select(n => $"N'{n}'"))}))";
}
