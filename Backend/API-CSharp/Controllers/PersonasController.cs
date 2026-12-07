using System.Data;
using Dapper;
using MediCentralAPI.Data;
using MediCentralAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCentralAPI.Controllers;

// Módulo "Personas": datos básicos + teléfonos, correos y direcciones.
// Consulta: cualquier rol del personal. Crear/editar/eliminar contactos: solo Administrador.
// Las personas NO se crean aquí: nacen junto con el paciente, doctor, enfermero o administrativo
// (SP_REGISTRAR_PACIENTE, SP_REGISTRAR_PERSONAL_MEDICO, api/personal-administrativo).
[ApiController]
[Route("api/personas")]
public class PersonasController : ControllerBase
{
    private readonly Db _db;
    public PersonasController(Db db) => _db = db;

    // Tablas de contacto (nombres fijos del código, nunca vienen del cliente).
    private sealed record Tabla(string Nombre, string Id, string Etiqueta);
    private static readonly Tabla Tel = new("TelefonoPersona", "idTelefono", "teléfono");
    private static readonly Tabla Cor = new("CorreoPersona", "idCorreo", "correo");
    private static readonly Tabla Dir = new("DireccionPersona", "idDireccion", "dirección");

    // ---------- Personas ----------

    // GET api/personas?buscar=maria&incluirInactivos=true
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] string? buscar, [FromQuery] bool incluirInactivos = true)
    {
        using var cn = await _db.OpenAsync();
        // FN_EDAD_PERSONA se usa aquí también para mostrar la edad.
        var filas = await cn.QueryAsync(@"
            SELECT TOP (300)
                   p.idPersona, p.nombres, p.apellidos, p.nombres + ' ' + p.apellidos AS nombreCompleto,
                   p.numeroIdentificacion, p.idTipoIdentificacion, ti.nombre AS tipoIdentificacion,
                   p.fechaNacimiento, dbo.FN_EDAD_PERSONA(p.fechaNacimiento) AS edad, p.sexo,
                   p.idEstadoCivil, p.activo,
                   CONCAT_WS(', ',
                       CASE WHEN EXISTS (SELECT 1 FROM Paciente x WHERE x.idPersona = p.idPersona) THEN 'Paciente' END,
                       CASE WHEN EXISTS (SELECT 1 FROM Doctor x WHERE x.idPersona = p.idPersona) THEN 'Doctor' END,
                       CASE WHEN EXISTS (SELECT 1 FROM Enfermero x WHERE x.idPersona = p.idPersona) THEN 'Enfermero' END,
                       CASE WHEN EXISTS (SELECT 1 FROM PersonalAdministrativo x WHERE x.idPersona = p.idPersona) THEN 'Administrativo' END,
                       CASE WHEN EXISTS (SELECT 1 FROM Usuario x WHERE x.idPersona = p.idPersona) THEN 'Usuario' END) AS roles,
                   (SELECT TOP 1 t.numeroTelefono FROM TelefonoPersona t WHERE t.idPersona = p.idPersona ORDER BY t.principal DESC, t.idTelefono) AS telefono,
                   (SELECT TOP 1 c.correo FROM CorreoPersona c WHERE c.idPersona = p.idPersona ORDER BY c.principal DESC, c.idCorreo) AS correo
            FROM Persona p
            JOIN TipoIdentificacion ti ON ti.idTipoIdentificacion = p.idTipoIdentificacion
            WHERE (@incluirInactivos = 1 OR p.activo = '1')
              AND (@buscar IS NULL
                   OR p.nombres + ' ' + p.apellidos LIKE '%' + @buscar + '%'
                   OR p.numeroIdentificacion LIKE '%' + @buscar + '%')
            ORDER BY p.apellidos, p.nombres",
            new { buscar = string.IsNullOrWhiteSpace(buscar) ? null : buscar.Trim(), incluirInactivos = incluirInactivos ? 1 : 0 });
        return Ok(filas);
    }

    // GET api/personas/5  → datos + teléfonos + correos + direcciones
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        using var cn = await _db.OpenAsync();
        using var multi = await cn.QueryMultipleAsync(@"
            SELECT p.idPersona, p.nombres, p.apellidos, p.numeroIdentificacion, p.idTipoIdentificacion,
                   ti.nombre AS tipoIdentificacion, p.fechaNacimiento, dbo.FN_EDAD_PERSONA(p.fechaNacimiento) AS edad,
                   p.sexo, p.idEstadoCivil, p.fechaRegistro, p.activo
            FROM Persona p JOIN TipoIdentificacion ti ON ti.idTipoIdentificacion = p.idTipoIdentificacion
            WHERE p.idPersona = @id;

            SELECT idTelefono, numeroTelefono, tipoTelefono, principal
            FROM TelefonoPersona WHERE idPersona = @id ORDER BY principal DESC, idTelefono;

            SELECT idCorreo, correo, principal
            FROM CorreoPersona WHERE idPersona = @id ORDER BY principal DESC, idCorreo;

            SELECT d.idDireccion, d.idMunicipio, m.nombre AS municipio, dep.nombre AS departamento,
                   d.direccionExacta, d.referencia, d.tipoDireccion, d.principal
            FROM DireccionPersona d
            JOIN Municipio m ON m.idMunicipio = d.idMunicipio
            JOIN Departamento dep ON dep.idDepartamento = m.idDepartamento
            WHERE d.idPersona = @id ORDER BY d.principal DESC, d.idDireccion;", new { id });

        var persona = await multi.ReadSingleOrDefaultAsync();
        if (persona is null) return NotFound(new { error = "La persona no existe." });
        return Ok(new
        {
            persona,
            telefonos = (await multi.ReadAsync()).ToList(),
            correos = (await multi.ReadAsync()).ToList(),
            direcciones = (await multi.ReadAsync()).ToList(),
        });
    }

    // PUT api/personas/5  → solo datos básicos
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Editar(int id, [FromBody] PersonaEditar m)
    {
        if (m.FechaNacimiento.Date > DateTime.Today || m.FechaNacimiento.Year < 1900)
            return BadRequest(new { error = "La fecha de nacimiento no es válida." });

        using var cn = await _db.OpenAsync();
        if (!await Existe(cn, id)) return NotFound(new { error = "La persona no existe." });

        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TipoIdentificacion WHERE idTipoIdentificacion = @t AND activo = '1'", new { t = m.IdTipoIdentificacion }) == 0)
            return BadRequest(new { error = "El tipo de identificación no existe o está inactivo." });

        if (m.IdEstadoCivil is not null &&
            await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EstadoCivil WHERE idEstadoCivil = @e AND activo = '1'", new { e = m.IdEstadoCivil }) == 0)
            return BadRequest(new { error = "El estado civil no existe o está inactivo." });

        if (await cn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM Persona WHERE idTipoIdentificacion = @t AND numeroIdentificacion = @n AND idPersona <> @id",
                new { t = m.IdTipoIdentificacion, n = m.NumeroIdentificacion.Trim(), id }) > 0)
            return Conflict(new { error = "Ya existe otra persona con ese número de identificación." });

        await cn.ExecuteAsync(@"
            UPDATE Persona SET nombres = @Nombres, apellidos = @Apellidos, numeroIdentificacion = @Num,
                   fechaNacimiento = @FechaNacimiento, sexo = @Sexo, idTipoIdentificacion = @IdTipoIdentificacion,
                   idEstadoCivil = @IdEstadoCivil, activo = @Activo
            WHERE idPersona = @id",
            new { m.Nombres, m.Apellidos, Num = m.NumeroIdentificacion.Trim(), m.FechaNacimiento, m.Sexo,
                  m.IdTipoIdentificacion, m.IdEstadoCivil, Activo = m.Activo ? "1" : "0", id });
        return Ok(new { mensaje = "Persona actualizada correctamente." });
    }

    // ---------- Teléfonos ----------

    [HttpPost("{id:int}/telefonos")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> AgregarTelefono(int id, [FromBody] TelefonoGuardar m)
    {
        using var cn = await _db.OpenAsync();
        if (!await Existe(cn, id)) return NotFound(new { error = "La persona no existe." });
        var numero = m.NumeroTelefono.Trim();
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TelefonoPersona WHERE idPersona = @id AND numeroTelefono = @numero", new { id, numero }) > 0)
            return Conflict(new { error = "Esa persona ya tiene registrado ese teléfono." });

        var principal = m.Principal || await Cuenta(cn, Tel, id) == 0;   // el primero siempre es principal
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Tel, id);
        await cn.ExecuteAsync(@"INSERT INTO TelefonoPersona (idPersona, numeroTelefono, tipoTelefono, principal)
                                VALUES (@id, @numero, @tipo, @p)",
            new { id, numero, tipo = m.TipoTelefono ?? "Móvil", p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Teléfono agregado." });
    }

    [HttpPut("{id:int}/telefonos/{idTelefono:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> EditarTelefono(int id, int idTelefono, [FromBody] TelefonoGuardar m)
    {
        using var cn = await _db.OpenAsync();
        var actual = await EsPrincipal(cn, Tel, id, idTelefono);
        if (actual is null) return NotFound(new { error = "El teléfono no existe para esa persona." });
        var numero = m.NumeroTelefono.Trim();
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TelefonoPersona WHERE idPersona = @id AND numeroTelefono = @numero AND idTelefono <> @idTelefono", new { id, numero, idTelefono }) > 0)
            return Conflict(new { error = "Esa persona ya tiene registrado ese teléfono." });

        var principal = m.Principal || actual.Value;   // para cambiar el principal se marca OTRO como principal
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Tel, id);
        await cn.ExecuteAsync(@"UPDATE TelefonoPersona SET numeroTelefono = @numero, tipoTelefono = @tipo, principal = @p
                                WHERE idTelefono = @idTelefono AND idPersona = @id",
            new { id, idTelefono, numero, tipo = m.TipoTelefono ?? "Móvil", p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Teléfono actualizado." });
    }

    [HttpDelete("{id:int}/telefonos/{idTelefono:int}")]
    [Authorize(Roles = "Administrador")]
    public Task<IActionResult> EliminarTelefono(int id, int idTelefono) => EliminarContacto(Tel, id, idTelefono);

    // ---------- Correos ----------

    [HttpPost("{id:int}/correos")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> AgregarCorreo(int id, [FromBody] CorreoGuardar m)
    {
        using var cn = await _db.OpenAsync();
        if (!await Existe(cn, id)) return NotFound(new { error = "La persona no existe." });
        var correo = m.Correo.Trim();
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM CorreoPersona WHERE idPersona = @id AND correo = @correo", new { id, correo }) > 0)
            return Conflict(new { error = "Esa persona ya tiene registrado ese correo." });

        var principal = m.Principal || await Cuenta(cn, Cor, id) == 0;
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Cor, id);
        await cn.ExecuteAsync("INSERT INTO CorreoPersona (idPersona, correo, principal) VALUES (@id, @correo, @p)",
            new { id, correo, p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Correo agregado." });
    }

    [HttpPut("{id:int}/correos/{idCorreo:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> EditarCorreo(int id, int idCorreo, [FromBody] CorreoGuardar m)
    {
        using var cn = await _db.OpenAsync();
        var actual = await EsPrincipal(cn, Cor, id, idCorreo);
        if (actual is null) return NotFound(new { error = "El correo no existe para esa persona." });
        var correo = m.Correo.Trim();
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM CorreoPersona WHERE idPersona = @id AND correo = @correo AND idCorreo <> @idCorreo", new { id, correo, idCorreo }) > 0)
            return Conflict(new { error = "Esa persona ya tiene registrado ese correo." });

        var principal = m.Principal || actual.Value;
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Cor, id);
        await cn.ExecuteAsync("UPDATE CorreoPersona SET correo = @correo, principal = @p WHERE idCorreo = @idCorreo AND idPersona = @id",
            new { id, idCorreo, correo, p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Correo actualizado." });
    }

    [HttpDelete("{id:int}/correos/{idCorreo:int}")]
    [Authorize(Roles = "Administrador")]
    public Task<IActionResult> EliminarCorreo(int id, int idCorreo) => EliminarContacto(Cor, id, idCorreo);

    // ---------- Direcciones ----------

    [HttpPost("{id:int}/direcciones")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> AgregarDireccion(int id, [FromBody] DireccionGuardar m)
    {
        using var cn = await _db.OpenAsync();
        if (!await Existe(cn, id)) return NotFound(new { error = "La persona no existe." });
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Municipio WHERE idMunicipio = @m AND activo = '1'", new { m = m.IdMunicipio }) == 0)
            return BadRequest(new { error = "El municipio no existe o está inactivo." });

        var principal = m.Principal || await Cuenta(cn, Dir, id) == 0;
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Dir, id);
        await cn.ExecuteAsync(@"INSERT INTO DireccionPersona (idPersona, idMunicipio, direccionExacta, referencia, tipoDireccion, principal)
                                VALUES (@id, @IdMunicipio, @DireccionExacta, @Referencia, @tipo, @p)",
            new { id, m.IdMunicipio, DireccionExacta = m.DireccionExacta.Trim(), m.Referencia, tipo = m.TipoDireccion ?? "Residencia", p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Dirección agregada." });
    }

    [HttpPut("{id:int}/direcciones/{idDireccion:int}")]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> EditarDireccion(int id, int idDireccion, [FromBody] DireccionGuardar m)
    {
        using var cn = await _db.OpenAsync();
        var actual = await EsPrincipal(cn, Dir, id, idDireccion);
        if (actual is null) return NotFound(new { error = "La dirección no existe para esa persona." });
        if (await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Municipio WHERE idMunicipio = @m AND activo = '1'", new { m = m.IdMunicipio }) == 0)
            return BadRequest(new { error = "El municipio no existe o está inactivo." });

        var principal = m.Principal || actual.Value;
        using var tx = cn.BeginTransaction();
        if (principal) await QuitarPrincipal(cn, tx, Dir, id);
        await cn.ExecuteAsync(@"UPDATE DireccionPersona SET idMunicipio = @IdMunicipio, direccionExacta = @DireccionExacta,
                                       referencia = @Referencia, tipoDireccion = @tipo, principal = @p
                                WHERE idDireccion = @idDireccion AND idPersona = @id",
            new { id, idDireccion, m.IdMunicipio, DireccionExacta = m.DireccionExacta.Trim(), m.Referencia, tipo = m.TipoDireccion ?? "Residencia", p = principal ? "1" : "0" }, tx);
        tx.Commit();
        return Ok(new { mensaje = "Dirección actualizada." });
    }

    [HttpDelete("{id:int}/direcciones/{idDireccion:int}")]
    [Authorize(Roles = "Administrador")]
    public Task<IActionResult> EliminarDireccion(int id, int idDireccion) => EliminarContacto(Dir, id, idDireccion);

    // ---------- Ayudas ----------

    private static async Task<bool> Existe(IDbConnection cn, int id) =>
        await cn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Persona WHERE idPersona = @id", new { id }) > 0;

    private static Task<int> Cuenta(IDbConnection cn, Tabla t, int idPersona) =>
        cn.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM {t.Nombre} WHERE idPersona = @idPersona", new { idPersona });

    // null = no existe para esa persona; true/false = si es el principal.
    private static async Task<bool?> EsPrincipal(IDbConnection cn, Tabla t, int idPersona, int idContacto)
    {
        var p = await cn.ExecuteScalarAsync<string?>($"SELECT principal FROM {t.Nombre} WHERE {t.Id} = @idContacto AND idPersona = @idPersona", new { idContacto, idPersona });
        return p is null ? null : p == "1";
    }

    // El índice único filtrado (UX_*_principal) solo admite UN principal por persona: se libera antes de marcar otro.
    private static Task QuitarPrincipal(IDbConnection cn, IDbTransaction tx, Tabla t, int idPersona) =>
        cn.ExecuteAsync($"UPDATE {t.Nombre} SET principal = '0' WHERE idPersona = @idPersona AND principal = '1'", new { idPersona }, tx);

    private async Task<IActionResult> EliminarContacto(Tabla t, int idPersona, int idContacto)
    {
        using var cn = await _db.OpenAsync();
        var eraPrincipal = await EsPrincipal(cn, t, idPersona, idContacto);
        if (eraPrincipal is null) return NotFound(new { error = $"El {t.Etiqueta} no existe para esa persona." });

        using var tx = cn.BeginTransaction();
        await cn.ExecuteAsync($"DELETE FROM {t.Nombre} WHERE {t.Id} = @idContacto AND idPersona = @idPersona", new { idContacto, idPersona }, tx);
        if (eraPrincipal == true)   // si quedan otros, el más antiguo pasa a ser el principal
            await cn.ExecuteAsync($"UPDATE {t.Nombre} SET principal = '1' WHERE {t.Id} = (SELECT TOP 1 {t.Id} FROM {t.Nombre} WHERE idPersona = @idPersona ORDER BY {t.Id})", new { idPersona }, tx);
        tx.Commit();
        return Ok(new { mensaje = $"Se eliminó el registro de {t.Etiqueta}." });
    }
}
