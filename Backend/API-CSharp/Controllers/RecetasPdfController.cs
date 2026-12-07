using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MediCentral.Api.Controllers; // AJUSTE: use el namespace de sus otros controladores

// Requiere el paquete NuGet QuestPDF (el mismo que usa el PDF del expediente).
[ApiController]
[Route("api/recetas")]
[Authorize(Roles = "Administrador,Doctor,Enfermero")]
public class RecetasPdfController : ControllerBase
{
    private readonly string _cs;

    public RecetasPdfController(IConfiguration config)
        => _cs = config.GetConnectionString("DefaultConnection")
                 // Si su cadena tiene otro nombre, se usa la primera de la sección ConnectionStrings
                 ?? config.GetSection("ConnectionStrings").GetChildren().FirstOrDefault(c => !string.IsNullOrWhiteSpace(c.Value))?.Value
                 ?? throw new InvalidOperationException("No hay ninguna cadena en ConnectionStrings de appsettings.json.");

    private record Linea(string Medicamento, string? Concentracion, string? Dosis, string? Frecuencia,
                         string? Duracion, int Cantidad, string? Unidad, string? Indicaciones);

    // GET /api/recetas/{idReceta}/pdf
    [HttpGet("{idReceta:int}/pdf")]
    public async Task<IActionResult> Pdf(int idReceta)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        await using var cn = new SqlConnection(_cs);
        await cn.OpenAsync();

        // Encabezado: receta + paciente + doctor
        string paciente, expediente, doctor, colegiacion;
        DateTime fecha; string? generales, estado;
        await using (var cmd = new SqlCommand(@"
            SELECT r.fechaEmision, r.indicacionesGenerales, r.estadoReceta,
                   pp.nombres + ' ' + pp.apellidos, pa.numeroExpediente,
                   pd.nombres + ' ' + pd.apellidos, d.numeroColegiacion
            FROM Receta r
            INNER JOIN ConsultaMedica cm ON cm.idConsulta = r.idConsulta
            INNER JOIN Cita c ON c.idCita = cm.idCita
            INNER JOIN Paciente pa ON pa.idPaciente = c.idPaciente
            INNER JOIN Persona pp ON pp.idPersona = pa.idPersona
            INNER JOIN Doctor d ON d.idDoctor = cm.idDoctor
            INNER JOIN Persona pd ON pd.idPersona = d.idPersona
            WHERE r.idReceta = @id;", cn))
        {
            cmd.Parameters.AddWithValue("@id", idReceta);
            await using var rd = await cmd.ExecuteReaderAsync();
            if (!await rd.ReadAsync()) return NotFound(new { error = "No se encontró la receta." });
            fecha = rd.GetDateTime(0);
            generales = rd.IsDBNull(1) ? null : rd.GetString(1);
            estado = rd.IsDBNull(2) ? null : rd.GetString(2);
            paciente = rd.GetString(3); expediente = rd.GetString(4);
            doctor = rd.GetString(5); colegiacion = rd.GetString(6);
        }

        // Detalle: usa la vista v_recetas_detalle (+ concentración del medicamento)
        var lineas = new List<Linea>();
        await using (var cmd = new SqlCommand(@"
            SELECT v.nombreMedicamento, m.concentracion, v.dosis, v.frecuencia,
                   v.duracion, v.cantidad, v.unidadMedida, v.indicaciones
            FROM v_recetas_detalle v
            INNER JOIN Medicamento m ON m.idMedicamento = v.idMedicamento
            WHERE v.idReceta = @id
            ORDER BY v.nombreMedicamento;", cn))
        {
            cmd.Parameters.AddWithValue("@id", idReceta);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
                lineas.Add(new Linea(rd.GetString(0), rd.IsDBNull(1) ? null : rd.GetString(1),
                    rd.IsDBNull(2) ? null : rd.GetString(2), rd.IsDBNull(3) ? null : rd.GetString(3),
                    rd.IsDBNull(4) ? null : rd.GetString(4), rd.GetInt32(5),
                    rd.IsDBNull(6) ? null : rd.GetString(6), rd.IsDBNull(7) ? null : rd.GetString(7)));
        }

        var bytes = Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(11));

                page.Header().Column(col =>
                {
                    col.Item().Text("MediCentral").Bold().FontSize(20).FontColor("#1f6f78");
                    col.Item().Text($"Receta médica #{idReceta}").FontSize(13);
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor("#d5dfe0");
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(6);
                    col.Item().Text(t => { t.Span("Paciente: ").SemiBold(); t.Span($"{paciente} ({expediente})"); });
                    col.Item().Text(t => { t.Span("Doctor: ").SemiBold(); t.Span($"{doctor} · Colegiación {colegiacion}"); });
                    col.Item().Text(t => { t.Span("Fecha de emisión: ").SemiBold(); t.Span($"{fecha:dd/MM/yyyy}"); if (estado != null) t.Span($" · {estado}"); });

                    col.Item().PaddingTop(10).Table(tabla =>
                    {
                        tabla.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(3); c.RelativeColumn(1.5f); c.RelativeColumn(2); c.RelativeColumn(1.5f); c.RelativeColumn(1.5f);
                        });
                        tabla.Header(h =>
                        {
                            foreach (var titulo in new[] { "Medicamento", "Dosis", "Frecuencia", "Duración", "Cantidad" })
                                h.Cell().Background("#eef3f3").Padding(4).Text(titulo).SemiBold();
                        });
                        foreach (var l in lineas)
                        {
                            tabla.Cell().BorderBottom(1).BorderColor("#e1e8e8").Padding(4)
                                 .Text($"{l.Medicamento}{(l.Concentracion != null ? " " + l.Concentracion : "")}");
                            tabla.Cell().BorderBottom(1).BorderColor("#e1e8e8").Padding(4).Text(l.Dosis ?? "");
                            tabla.Cell().BorderBottom(1).BorderColor("#e1e8e8").Padding(4).Text(l.Frecuencia ?? "");
                            tabla.Cell().BorderBottom(1).BorderColor("#e1e8e8").Padding(4).Text(l.Duracion ?? "");
                            tabla.Cell().BorderBottom(1).BorderColor("#e1e8e8").Padding(4).Text($"{l.Cantidad} {l.Unidad}");
                        }
                    });

                    if (!string.IsNullOrWhiteSpace(generales))
                        col.Item().PaddingTop(10).Text(t => { t.Span("Indicaciones generales: ").SemiBold(); t.Span(generales); });

                    col.Item().PaddingTop(50).AlignRight().Width(200).Column(f =>
                    {
                        f.Item().LineHorizontal(1);
                        f.Item().AlignCenter().Text(doctor).FontSize(10);
                        f.Item().AlignCenter().Text($"Colegiación {colegiacion}").FontSize(9).FontColor("#5f7a7f");
                    });
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Documento generado por MediCentral · Página ").FontSize(9);
                    t.CurrentPageNumber().FontSize(9);
                });
            });
        }).GeneratePdf();

        return File(bytes, "application/pdf", $"Receta_{idReceta}.pdf");
    }
}
