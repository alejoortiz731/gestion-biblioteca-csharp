using System;
using System.Collections.Generic;
using System.Linq;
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
    }
}