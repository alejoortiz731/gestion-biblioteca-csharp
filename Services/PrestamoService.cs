using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;
using SystemBooks.Repositories;

namespace SystemBooks.Services
{
    public class PrestamoService
    {
        private readonly IPrestamoRepository _prestamoRepo;
        private readonly ILibroRepository? _libroRepo;
        private readonly IUsuarioRepository? _usuarioRepo;
        private readonly Database? _database;

        public PrestamoService(
            IPrestamoRepository prestamoRepo,
            ILibroRepository? libroRepo = null,
            IUsuarioRepository? usuarioRepo = null,
            Database? database = null)
        {
            _prestamoRepo = prestamoRepo ?? throw new ArgumentNullException(nameof(prestamoRepo));
            _libroRepo = libroRepo;
            _usuarioRepo = usuarioRepo;
            _database = database;
        }

        public int TotalPrestamos() => _prestamoRepo.ObtenerTodos().Count;

        public int ContarPrestamosVencidos() =>
            _prestamoRepo.ObtenerTodos().Count(p => p.EstaVencido());

        public int ContarPrestamosDevueltos() =>
            _prestamoRepo.ObtenerTodos().Count(p => p.Estado == EstadoPrestamo.Devuelto);

        public double PromedioDiasPrestamo()
        {
            var prestamos = _prestamoRepo.ObtenerTodos();
            return prestamos.Count > 0 ? prestamos.Average(p => p.DiasTranscurridos()) : 0.0;
        }

        // KPI con ExecuteScalar()
        public long ContarPrestamosActivos()
        {
            if (_database is null)
                return _prestamoRepo.ObtenerTodos().Count(p => p.Estado == EstadoPrestamo.Activo);

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM prestamos WHERE estado = $estado;";
            command.Parameters.AddWithValue("$estado", EstadoPrestamo.Activo.ToString());
            object? result = command.ExecuteScalar();
            return result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
        }

        public bool AgregarPrestamo(Prestamo prestamo)
        {
            if (prestamo is null) throw new ArgumentNullException(nameof(prestamo));
            if (_database is null) return false;

            using var connection = _database.GetConnection();
            using var cmdLibro = connection.CreateCommand();
            cmdLibro.CommandText = "SELECT id FROM libros WHERE isbn = $isbn;";
            cmdLibro.Parameters.AddWithValue("$isbn", prestamo.LibroPrestado.Isbn.Trim());
            object? libroIdObj = cmdLibro.ExecuteScalar();

            using var cmdUsuario = connection.CreateCommand();
            cmdUsuario.CommandText = "SELECT id FROM usuarios WHERE documento = $documento;";
            cmdUsuario.Parameters.AddWithValue("$documento", prestamo.UsuarioPrestatario.Documento.Trim());
            object? usuarioIdObj = cmdUsuario.ExecuteScalar();

            if (libroIdObj is null || libroIdObj == DBNull.Value || usuarioIdObj is null || usuarioIdObj == DBNull.Value)
                return false;

            long libroId = Convert.ToInt64(libroIdObj);
            long usuarioId = Convert.ToInt64(usuarioIdObj);
            return _prestamoRepo.Crear(prestamo, libroId, usuarioId) > 0;
        }

        public IReadOnlyList<Prestamo> ObtenerTodos() => _prestamoRepo.ObtenerTodos();

        public IReadOnlyList<Prestamo> ObtenerActivos() =>
            _prestamoRepo.ObtenerTodos().Where(p => p.Estado == EstadoPrestamo.Activo).ToList();

        public IReadOnlyList<Prestamo> ObtenerCerrados() =>
            _prestamoRepo.ObtenerTodos().Where(p => p.Estado == EstadoPrestamo.Devuelto).ToList();

        public Prestamo? BuscarPorId(long id) => _prestamoRepo.ObtenerPorId(id);

        public IReadOnlyList<Prestamo> BuscarPorEstado(EstadoPrestamo estado) =>
            _prestamoRepo.ObtenerTodos().Where(p => p.Estado == estado).ToList();

        public IReadOnlyList<Prestamo> OrdenarPorFechaLimite() =>
            _prestamoRepo.ObtenerTodos()
                .OrderBy(p => p.FechaPrestamo.AddDays(7))
                .ToList();

        public bool EliminarPrestamoPorId(long id) => _prestamoRepo.Eliminar(id);

        public (int Total, int Activos, int Vencidos, int Devueltos, double PromedioDias) ObtenerKpisPrestamos()
        {
            var prestamos = _prestamoRepo.ObtenerTodos();
            int activos = prestamos.Count(p => p.Estado == EstadoPrestamo.Activo);
            int vencidos = prestamos.Count(p => p.EstaVencido());
            int devueltos = prestamos.Count(p => p.Estado == EstadoPrestamo.Devuelto);
            double promedioDias = prestamos.Count > 0
                ? prestamos.Average(p => p.DiasTranscurridos())
                : 0.0;

            return (prestamos.Count, activos, vencidos, devueltos, promedioDias);
        }

        public long RegistrarPrestamoTransaccional(string criterioLibro, string documentoUsuario)
        {
            if (_database is null)
                throw new InvalidOperationException("La base de datos no está configurada en PrestamoService.");

            using var connection = _database.GetConnection();
            using var transaction = connection.BeginTransaction();

            try
            {
                long libroId;
                bool disponible;
                string tituloLibro;

                using (var cmdLibro = connection.CreateCommand())
                {
                    cmdLibro.Transaction = transaction;
                    string limpio = (criterioLibro ?? string.Empty).Trim();
                    if (limpio.StartsWith("#")) limpio = limpio[1..];

                    if (int.TryParse(limpio, out int posicion) && posicion >= 1)
                    {
                        cmdLibro.CommandText = @"
                            SELECT id, titulo, disponible
                            FROM libros
                            ORDER BY id ASC
                            LIMIT 1 OFFSET $offset;
                        ";
                        cmdLibro.Parameters.AddWithValue("$offset", posicion - 1);
                    }
                    else
                    {
                        cmdLibro.CommandText = @"
                            SELECT id, titulo, disponible
                            FROM libros
                            WHERE isbn = $isbn;
                        ";
                        cmdLibro.Parameters.AddWithValue("$isbn", limpio);
                    }

                    using var readerLibro = cmdLibro.ExecuteReader();
                    if (!readerLibro.Read())
                        throw new LibroNoDisponibleException($"No se encontró un libro con '{criterioLibro}'.");

                    libroId = readerLibro.GetInt64(readerLibro.GetOrdinal("id"));
                    tituloLibro = readerLibro.GetString(readerLibro.GetOrdinal("titulo"));
                    disponible = readerLibro.GetInt32(readerLibro.GetOrdinal("disponible")) == 1;
                }

                if (!disponible)
                    throw new LibroNoDisponibleException($"El libro '{tituloLibro}' ya se encuentra prestado.");

                long usuarioId;
                bool activo;
                string nombreUsuario;

                using (var cmdUsuario = connection.CreateCommand())
                {
                    cmdUsuario.Transaction = transaction;
                    cmdUsuario.CommandText = @"
                        SELECT id, nombre, activo
                        FROM usuarios
                        WHERE documento = $documento;
                    ";
                    cmdUsuario.Parameters.AddWithValue("$documento", (documentoUsuario ?? string.Empty).Trim());

                    using var readerUsuario = cmdUsuario.ExecuteReader();
                    if (!readerUsuario.Read())
                        throw new UsuarioInactivoException($"No existe un usuario con documento '{documentoUsuario}'.");

                    usuarioId = readerUsuario.GetInt64(readerUsuario.GetOrdinal("id"));
                    nombreUsuario = readerUsuario.GetString(readerUsuario.GetOrdinal("nombre"));
                    activo = readerUsuario.GetInt32(readerUsuario.GetOrdinal("activo")) == 1;
                }

                if (!activo)
                    throw new UsuarioInactivoException($"El usuario '{nombreUsuario}' está inactivo y no puede recibir préstamos.");

                DateTime fechaPrestamo = DateTime.Now;
                DateTime fechaLimite = fechaPrestamo.AddDays(7);
                long nuevoPrestamoId;

                using (var cmdInsert = connection.CreateCommand())
                {
                    cmdInsert.Transaction = transaction;
                    cmdInsert.CommandText = @"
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
                            NULL,
                            'Activo'
                        )
                        RETURNING id;
                    ";
                    cmdInsert.Parameters.AddWithValue("$libroId", libroId);
                    cmdInsert.Parameters.AddWithValue("$usuarioId", usuarioId);
                    cmdInsert.Parameters.AddWithValue("$fechaPrestamo", fechaPrestamo.ToString("o", CultureInfo.InvariantCulture));
                    cmdInsert.Parameters.AddWithValue("$fechaLimite", fechaLimite.ToString("o", CultureInfo.InvariantCulture));

                    object? scalar = cmdInsert.ExecuteScalar();
                    nuevoPrestamoId = scalar is null || scalar == DBNull.Value ? 0L : Convert.ToInt64(scalar);
                }

                using (var cmdUpdateLibro = connection.CreateCommand())
                {
                    cmdUpdateLibro.Transaction = transaction;
                    cmdUpdateLibro.CommandText = @"
                        UPDATE libros
                        SET disponible = 0
                        WHERE id = $libroId;
                    ";
                    cmdUpdateLibro.Parameters.AddWithValue("$libroId", libroId);
                    cmdUpdateLibro.ExecuteNonQuery();
                }

                transaction.Commit();
                return nuevoPrestamoId;
            }
            catch
            {
                try { transaction.Rollback(); } catch { }
                throw;
            }
        }

        public void RegistrarDevolucionTransaccional(long prestamoId)
        {
            if (_database is null)
                throw new InvalidOperationException("La base de datos no está configurada en PrestamoService.");

            using var connection = _database.GetConnection();
            using var transaction = connection.BeginTransaction();

            try
            {
                long libroId;
                string estadoActual;

                using (var cmdBuscar = connection.CreateCommand())
                {
                    cmdBuscar.Transaction = transaction;
                    cmdBuscar.CommandText = @"
                        SELECT libro_id, estado
                        FROM prestamos
                        WHERE id = $id;
                    ";
                    cmdBuscar.Parameters.AddWithValue("$id", prestamoId);

                    using var reader = cmdBuscar.ExecuteReader();
                    if (!reader.Read())
                        throw new PrestamoInvalidoException($"No existe un préstamo con ID {prestamoId}.");

                    libroId = reader.GetInt64(reader.GetOrdinal("libro_id"));
                    estadoActual = reader.GetString(reader.GetOrdinal("estado"));
                }

                if (string.Equals(estadoActual, EstadoPrestamo.Devuelto.ToString(), StringComparison.OrdinalIgnoreCase))
                    throw new PrestamoInvalidoException($"El préstamo con ID {prestamoId} ya fue devuelto anteriormente.");

                using (var cmdPrestamo = connection.CreateCommand())
                {
                    cmdPrestamo.Transaction = transaction;
                    cmdPrestamo.CommandText = @"
                        UPDATE prestamos
                        SET estado = 'Devuelto',
                            fecha_devolucion = $fechaDevolucion
                        WHERE id = $id;
                    ";
                    cmdPrestamo.Parameters.AddWithValue("$id", prestamoId);
                    cmdPrestamo.Parameters.AddWithValue("$fechaDevolucion", DateTime.Now.ToString("o", CultureInfo.InvariantCulture));
                    cmdPrestamo.ExecuteNonQuery();
                }

                using (var cmdLibro = connection.CreateCommand())
                {
                    cmdLibro.Transaction = transaction;
                    cmdLibro.CommandText = @"
                        UPDATE libros
                        SET disponible = 1
                        WHERE id = $libroId;
                    ";
                    cmdLibro.Parameters.AddWithValue("$libroId", libroId);
                    cmdLibro.ExecuteNonQuery();
                }

                transaction.Commit();
            }
            catch
            {
                try { transaction.Rollback(); } catch { }
                throw;
            }
        }
    }
}