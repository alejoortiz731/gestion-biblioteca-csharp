using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public class PrestamoRepository : IPrestamoRepository
    {
        private readonly Database _database;

        public PrestamoRepository(Database database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public long Crear(Prestamo prestamo, long libroId, long usuarioId)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            DateTime fechaPrestamo = prestamo.FechaPrestamo == default ? DateTime.Now : prestamo.FechaPrestamo;
            DateTime fechaLimite = fechaPrestamo.AddDays(7);

            command.CommandText = @"
                INSERT INTO prestamos (
                    libro_id,
                    usuario_id,
                    fecha_prestamo,
                    fecha_limite,
                    fecha_devolucion,
                    estado
                )
                VALUES (
                    $libroId,
                    $usuarioId,
                    $fechaPrestamo,
                    $fechaLimite,
                    $fechaDevolucion,
                    $estado
                )
                RETURNING id;
            ";

            command.Parameters.AddWithValue("$libroId", libroId);
            command.Parameters.AddWithValue("$usuarioId", usuarioId);
            command.Parameters.AddWithValue("$fechaPrestamo", fechaPrestamo.ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$fechaLimite", fechaLimite.ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue(
                "$fechaDevolucion",
                prestamo.FechaDevolucion.HasValue
                    ? prestamo.FechaDevolucion.Value.ToString("o", CultureInfo.InvariantCulture)
                    : DBNull.Value
            );
            command.Parameters.AddWithValue("$estado", prestamo.Estado.ToString());

            object? result = command.ExecuteScalar();
            long nuevoId = result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
            prestamo.Id = (int)nuevoId;
            return nuevoId;
        }

        public IReadOnlyList<Prestamo> ObtenerTodos()
        {
            var prestamos = new List<Prestamo>();

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT
                    p.id,
                    p.libro_id,
                    p.usuario_id,
                    p.fecha_prestamo,
                    p.fecha_limite,
                    p.fecha_devolucion,
                    p.estado,
                    l.isbn,
                    l.titulo,
                    l.autor,
                    l.anio,
                    l.disponible,
                    u.documento,
                    u.nombre,
                    u.email,
                    u.activo
                FROM prestamos p
                INNER JOIN libros l ON l.id = p.libro_id
                INNER JOIN usuarios u ON u.id = p.usuario_id
                ORDER BY p.id ASC;
            ";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                prestamos.Add(MapearPrestamo(reader));
            }

            return prestamos;
        }

        public Prestamo? ObtenerPorId(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT
                    p.id,
                    p.libro_id,
                    p.usuario_id,
                    p.fecha_prestamo,
                    p.fecha_limite,
                    p.fecha_devolucion,
                    p.estado,
                    l.isbn,
                    l.titulo,
                    l.autor,
                    l.anio,
                    l.disponible,
                    u.documento,
                    u.nombre,
                    u.email,
                    u.activo
                FROM prestamos p
                INNER JOIN libros l ON l.id = p.libro_id
                INNER JOIN usuarios u ON u.id = p.usuario_id
                WHERE p.id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            using var reader = command.ExecuteReader();
            return reader.Read() ? MapearPrestamo(reader) : null;
        }

        public bool Actualizar(Prestamo prestamo, long? libroId = null, long? usuarioId = null)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            if (libroId.HasValue && usuarioId.HasValue)
            {
                command.CommandText = @"
                    UPDATE prestamos
                    SET libro_id = $libroId,
                        usuario_id = $usuarioId,
                        fecha_prestamo = $fechaPrestamo,
                        fecha_limite = $fechaLimite,
                        fecha_devolucion = $fechaDevolucion,
                        estado = $estado
                    WHERE id = $id;
                ";
                command.Parameters.AddWithValue("$libroId", libroId.Value);
                command.Parameters.AddWithValue("$usuarioId", usuarioId.Value);
            }
            else
            {
                command.CommandText = @"
                    UPDATE prestamos
                    SET fecha_prestamo = $fechaPrestamo,
                        fecha_limite = $fechaLimite,
                        fecha_devolucion = $fechaDevolucion,
                        estado = $estado
                    WHERE id = $id;
                ";
            }

            command.Parameters.AddWithValue("$id", prestamo.Id);
            command.Parameters.AddWithValue("$fechaPrestamo", prestamo.FechaPrestamo.ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$fechaLimite", prestamo.FechaPrestamo.AddDays(7).ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue(
                "$fechaDevolucion",
                prestamo.FechaDevolucion.HasValue
                    ? prestamo.FechaDevolucion.Value.ToString("o", CultureInfo.InvariantCulture)
                    : DBNull.Value
            );
            command.Parameters.AddWithValue("$estado", prestamo.Estado.ToString());

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        public bool Eliminar(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM prestamos
                WHERE id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        private static Prestamo MapearPrestamo(SqliteDataReader reader)
        {
            int emailOrdinal = reader.GetOrdinal("email");
            int fechaDevOrdinal = reader.GetOrdinal("fecha_devolucion");

            var libro = new Libro
            {
                Isbn = reader.GetString(reader.GetOrdinal("isbn")),
                Titulo = reader.GetString(reader.GetOrdinal("titulo")),
                Autor = reader.GetString(reader.GetOrdinal("autor")),
                AnioPublicacion = reader.GetInt32(reader.GetOrdinal("anio")),
                Disponible = reader.GetInt32(reader.GetOrdinal("disponible")) == 1
            };

            var usuario = new Usuario
            {
                Documento = reader.GetString(reader.GetOrdinal("documento")),
                Nombre = reader.GetString(reader.GetOrdinal("nombre")),
                Email = reader.IsDBNull(emailOrdinal) ? string.Empty : reader.GetString(emailOrdinal),
                Activo = reader.GetInt32(reader.GetOrdinal("activo")) == 1
            };

            DateTime fechaPrestamo = DateTime.Parse(
                reader.GetString(reader.GetOrdinal("fecha_prestamo")),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind
            );

            DateTime? fechaDevolucion = null;
            if (!reader.IsDBNull(fechaDevOrdinal))
            {
                fechaDevolucion = DateTime.Parse(
                    reader.GetString(fechaDevOrdinal),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind
                );
            }

            string estadoTexto = reader.GetString(reader.GetOrdinal("estado"));
            EstadoPrestamo estado = Enum.TryParse<EstadoPrestamo>(estadoTexto, ignoreCase: true, out var parsed)
                ? parsed
                : EstadoPrestamo.Activo;

            return new Prestamo
            {
                Id = reader.GetInt32(reader.GetOrdinal("id")),
                LibroPrestado = libro,
                UsuarioPrestatario = usuario,
                FechaPrestamo = fechaPrestamo,
                FechaDevolucion = fechaDevolucion,
                Estado = estado
            };
        }
    }
}