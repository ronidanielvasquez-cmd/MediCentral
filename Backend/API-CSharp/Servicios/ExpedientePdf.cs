using MediCentralAPI.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MediCentralAPI.Servicios;

public static class ExpedientePdf
{
    private static readonly string Azul = Colors.Blue.Darken3;

    private static string S(string? v) => string.IsNullOrWhiteSpace(v) ? "—" : v.Trim();
    private static string F(DateTime? v) => v is null ? "—" : v.Value.ToString("dd/MM/yyyy");
    private static string FH(DateTime? v) => v is null ? "—" : v.Value.ToString("dd/MM/yyyy HH:mm");
    private static string N(decimal? v, string unidad) => v is null ? "—" : $"{v:0.##} {unidad}";

    public static byte[] Generar(Expediente e, string generadoPor)
    {
        var p = e.Paciente;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(36);
                page.DefaultTextStyle(t => t.FontSize(9.5f));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Text("MediCentral").FontSize(18).Bold().FontColor(Azul);
                        row.ConstantItem(220).AlignRight().Text("Expediente médico").FontSize(14).SemiBold();
                    });
                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Azul);
                });

                page.Content().PaddingVertical(8).Column(col =>
                {
                    col.Spacing(6);

                    Titulo(col, "Datos del paciente");
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(105); c.RelativeColumn(); c.ConstantColumn(105); c.RelativeColumn();
                        });
                        void Fila(string k1, string v1, string k2, string v2)
                        {
                            t.Cell().Element(Celda).Text(k1).SemiBold();
                            t.Cell().Element(Celda).Text(v1);
                            t.Cell().Element(Celda).Text(k2).SemiBold();
                            t.Cell().Element(Celda).Text(v2);
                        }
                        Fila("Expediente", S(p.NumeroExpediente), "Registrado el", F(p.FechaRegistro));
                        Fila("Nombre", S(p.NombreCompleto), "Identificación", $"{S(p.TipoIdentificacion)}: {S(p.NumeroIdentificacion)}");
                        Fila("Fecha de nacimiento", $"{F(p.FechaNacimiento)} ({(p.Edad is null ? "—" : p.Edad + " años")})", "Sexo", S(p.Sexo));
                        Fila("Estado civil", S(p.EstadoCivil), "Teléfono", S(p.Telefono));
                        Fila("Correo", S(p.Correo), "Observaciones", S(p.Observaciones));
                    });

                    Titulo(col, "Alergias");
                    Tabla(col, new[] { "Alergia", "Tipo", "Gravedad", "Detectada", "Observaciones" }, new float[] { 3, 2, 2, 2, 4 },
                        e.Alergias.Select(a => new[] { S(a.NombreAlergia), S(a.TipoAlergia), S(a.Gravedad), F(a.FechaDeteccion), S(a.Observaciones) }));

                    Titulo(col, "Antecedentes médicos");
                    Tabla(col, new[] { "Tipo", "Descripción" }, new float[] { 3, 8 },
                        e.Antecedentes.Select(a => new[] { S(a.TipoAntecedente), S(a.Descripcion) }));

                    Titulo(col, "Consultas");
                    Tabla(col, new[] { "Fecha y hora", "Doctor", "Motivo", "Observaciones" }, new float[] { 2.5f, 3, 3, 5 },
                        e.Consultas.Select(c => new[] { FH(c.FechaHoraConsulta), S(c.Doctor), S(c.Motivo), S(c.Observaciones) }));

                    Titulo(col, "Signos vitales");
                    Tabla(col, new[] { "Fecha", "Presión arterial", "Temperatura", "Frec. cardíaca", "Peso", "Estatura" }, new float[] { 2, 2.5f, 2, 2, 2, 2 },
                        e.SignosVitales.Select(s => new[] { F(s.Fecha), S(s.PresionArterial), N(s.TemperaturaC, "°C"),
                            s.FrecuenciaCardiacaPpm is null ? "—" : $"{s.FrecuenciaCardiacaPpm} ppm", N(s.PesoKg, "kg"), N(s.EstaturaCm, "cm") }));

                    Titulo(col, "Diagnósticos");
                    Tabla(col, new[] { "Fecha", "Código", "Diagnóstico", "Observaciones" }, new float[] { 2, 2, 4, 4 },
                        e.Diagnosticos.Select(d => new[] { F(d.Fecha), S(d.CodigoDiagnostico), S(d.NombreDiagnostico), S(d.Observaciones) }));

                    Titulo(col, "Recetas");
                    Tabla(col, new[] { "Emisión", "Estado", "Medicamento", "Dosis", "Frecuencia", "Duración" }, new float[] { 2, 2, 4, 2, 2.5f, 2 },
                        e.Recetas.Select(r => new[] { F(r.FechaEmision), S(r.EstadoReceta),
                            string.IsNullOrWhiteSpace(r.Concentracion) ? S(r.NombreMedicamento) : $"{S(r.NombreMedicamento)} {r.Concentracion}",
                            S(r.Dosis), S(r.Frecuencia), S(r.Duracion) }));

                    Titulo(col, "Tratamientos");
                    Tabla(col, new[] { "Tratamiento", "Estado", "Inicio", "Fin", "Descripción" }, new float[] { 3, 2, 2, 2, 5 },
                        e.Tratamientos.Select(t => new[] { S(t.NombreTratamiento), S(t.EstadoTratamiento), F(t.FechaInicio), F(t.FechaFin), S(t.Descripcion) }));

                    Titulo(col, "Exámenes de laboratorio");
                    Tabla(col, new[] { "Solicitado", "Examen", "Estado", "Resultado" }, new float[] { 2.5f, 4, 2, 5 },
                        e.Examenes.Select(x => new[] { F(x.FechaSolicitud), S(x.NombreExamen), S(x.EstadoOrden), Resultado(x) }));
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().DefaultTextStyle(t => t.FontSize(8).FontColor(Colors.Grey.Darken1))
                        .Text($"Generado por {generadoPor} el {DateTime.Now:dd/MM/yyyy HH:mm}. Documento con información médica confidencial.");
                    row.ConstantItem(90).AlignRight().DefaultTextStyle(t => t.FontSize(8)).Text(t =>
                    {
                        t.Span("Página ");
                        t.CurrentPageNumber();
                        t.Span(" de ");
                        t.TotalPages();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static string Resultado(ExpedienteExamen x)
    {
        if (string.IsNullOrWhiteSpace(x.Resultado)) return "Pendiente";
        var texto = x.Resultado.Trim();
        if (!string.IsNullOrWhiteSpace(x.UnidadMedida)) texto += " " + x.UnidadMedida.Trim();
        if (!string.IsNullOrWhiteSpace(x.RangoReferencia)) texto += $" (ref.: {x.RangoReferencia.Trim()})";
        return x.FechaResultado is null ? texto : $"{texto} — {F(x.FechaResultado)}";
    }

    private static void Titulo(QuestPDF.Fluent.ColumnDescriptor col, string texto) =>
        col.Item().PaddingTop(8).Text(texto).FontSize(12).Bold().FontColor(Azul);

    private static void Tabla(QuestPDF.Fluent.ColumnDescriptor col, string[] encabezados, float[] anchos, IEnumerable<string[]> filas)
    {
        var lista = filas.ToList();
        if (lista.Count == 0)
        {
            col.Item().Text("Sin registros.").Italic().FontColor(Colors.Grey.Darken1);
            return;
        }
        col.Item().Table(t =>
        {
            t.ColumnsDefinition(c => { foreach (var a in anchos) c.RelativeColumn(a); });
            t.Header(h => { foreach (var x in encabezados) h.Cell().Element(Encabezado).Text(x).SemiBold(); });
            foreach (var fila in lista)
                foreach (var v in fila)
                    t.Cell().Element(Celda).Text(v);
        });
    }

    private static IContainer Encabezado(IContainer c) => c.Background(Colors.Blue.Lighten4).Padding(4);
    private static IContainer Celda(IContainer c) => c.BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(4);
}
