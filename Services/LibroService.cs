using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;
using SystemBooks.Repositories;

namespace SystemBooks.Services
{
    public class LibroService
    {
        private readonly ILibroRepository _repositorio;
        private readonly Database? _database;

        public LibroService(ILibroRepository repositorio, Database? database = null)
        {
            _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
            _database = database;
        }

        // KPI con ExecuteScalar() (también accesible como TotalLibros())
        public long ContarTotalLibros()
        {
            if (_database is null)
                return _repositorio.ObtenerTodos().Count;

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM libros;";
            object? result = command.ExecuteScalar();
            return result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
        }

        public int TotalLibros() => (int)ContarTotalLibros();

        public int ContarLibrosDisponibles() =>
            _repositorio.ObtenerTodos().Count(l => l.Disponible);

        public int ContarLibrosPrestados() =>
            _repositorio.ObtenerTodos().Count(l => !l.Disponible);

        public long RegistrarLibro(string isbn, string titulo, string autor, int anioPublicacion)
        {
            if (string.IsNullOrWhiteSpace(titulo))
                throw new ArgumentException("El título del libro es obligatorio.", nameof(titulo));

            if (string.IsNullOrWhiteSpace(autor))
                throw new ArgumentException("El autor del libro es obligatorio.", nameof(autor));

            if (anioPublicacion <= 0 || anioPublicacion > DateTime.Now.Year + 1)
                throw new ArgumentOutOfRangeException(nameof(anioPublicacion), "El año de publicación no es válido.");

            string isbnLimpio = string.IsNullOrWhiteSpace(isbn)
                ? $"LIB-{Guid.NewGuid().ToString()[..8].ToUpperInvariant()}"
                : isbn.Trim();

            var libro = new Libro(isbnLimpio, titulo.Trim(), autor.Trim(), anioPublicacion)
            {
                Disponible = true
            };

            return _repositorio.Crear(libro);
        }

        public bool AgregarLibro(Libro libro)
        {
            if (libro is null) throw new ArgumentNullException(nameof(libro));
            if (string.IsNullOrWhiteSpace(libro.Titulo))
                throw new ArgumentException("El título del libro es obligatorio.");
            if (string.IsNullOrWhiteSpace(libro.Autor))
                throw new ArgumentException("El autor del libro es obligatorio.");
            if (libro.AnioPublicacion <= 0)
                throw new ArgumentOutOfRangeException(nameof(libro.AnioPublicacion), "El año debe ser mayor que cero.");

            if (string.IsNullOrWhiteSpace(libro.Isbn))
                libro.Isbn = $"LIB-{Guid.NewGuid().ToString()[..8].ToUpperInvariant()}";

            return _repositorio.Crear(libro) > 0;
        }

        public IReadOnlyList<Libro> ObtenerTodos() => _repositorio.ObtenerTodos();

        public IReadOnlyList<Libro> ObtenerDisponibles() =>
            _repositorio.ObtenerTodos().Where(l => l.Disponible).ToList();

        public IReadOnlyList<Libro> ObtenerPrestados() =>
            _repositorio.ObtenerTodos().Where(l => !l.Disponible).ToList();

        public Libro? BuscarPorIsbn(string isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn)) return null;
            return _repositorio.ObtenerPorIsbn(isbn.Trim());
        }

        public IReadOnlyList<Libro> BuscarPorTitulo(string titulo)
        {
            if (string.IsNullOrWhiteSpace(titulo)) return Array.Empty<Libro>();
            string filtro = titulo.Trim().ToLowerInvariant();
            return _repositorio.ObtenerTodos()
                .Where(l => l.Titulo.ToLowerInvariant().Contains(filtro))
                .ToList();
        }

        public IReadOnlyList<Libro> BuscarPorAutor(string autor)
        {
            if (string.IsNullOrWhiteSpace(autor)) return Array.Empty<Libro>();
            string filtro = autor.Trim().ToLowerInvariant();
            return _repositorio.ObtenerTodos()
                .Where(l => l.Autor.ToLowerInvariant().Contains(filtro))
                .ToList();
        }

        public IReadOnlyList<Libro> BuscarPorTituloOAutor(string termino)
        {
            if (string.IsNullOrWhiteSpace(termino)) return Array.Empty<Libro>();
            string filtro = termino.Trim().ToLowerInvariant();

            return _repositorio.ObtenerTodos()
                .Where(l => l.Titulo.ToLowerInvariant().Contains(filtro) ||
                            l.Autor.ToLowerInvariant().Contains(filtro))
                .ToList();
        }

        public IReadOnlyList<Libro> OrdenarPorTitulo() =>
            _repositorio.ObtenerTodos()
                .OrderBy(l => l.Titulo, StringComparer.OrdinalIgnoreCase)
                .ToList();

        public IReadOnlyList<Libro> OrdenarPorAnioDescendente() =>
            _repositorio.ObtenerTodos()
                .OrderByDescending(l => l.AnioPublicacion)
                .ToList();

        public bool ActualizarLibro(string isbnActual, string nuevoIsbn, string nuevoTitulo, string nuevoAutor, int nuevoAnio, bool disponible)
        {
            var existente = BuscarPorIsbn(isbnActual)
                ?? throw new KeyNotFoundException($"No existe un libro con ISBN '{isbnActual}'.");

            if (string.IsNullOrWhiteSpace(nuevoTitulo))
                throw new ArgumentException("El título no puede estar vacío.", nameof(nuevoTitulo));

            if (string.IsNullOrWhiteSpace(nuevoAutor))
                throw new ArgumentException("El autor no puede estar vacío.", nameof(nuevoAutor));

            if (nuevoAnio <= 0)
                throw new ArgumentOutOfRangeException(nameof(nuevoAnio), "El año debe ser mayor que cero.");

            var actualizado = new Libro(
                string.IsNullOrWhiteSpace(nuevoIsbn) ? existente.Isbn : nuevoIsbn.Trim(),
                nuevoTitulo.Trim(),
                nuevoAutor.Trim(),
                nuevoAnio
            )
            {
                Disponible = disponible
            };

            return _repositorio.Actualizar(actualizado, existente.Isbn);
        }

        public bool EliminarLibroPorId(long id)
        {
            try
            {
                return _repositorio.Eliminar(id);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new InvalidOperationException(
                    $"No se puede eliminar el libro con ID {id} porque tiene préstamos registrados.",
                    ex);
            }
        }

        public bool EliminarLibroPorIsbn(string isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn) || _database is null) return false;

            string isbnLimpio = isbn.Trim();

            try
            {
                using var connection = _database.GetConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM libros WHERE isbn = $isbn;";
                command.Parameters.AddWithValue("$isbn", isbnLimpio);
                return command.ExecuteNonQuery() > 0;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new InvalidOperationException(
                    $"No se puede eliminar el libro con ISBN '{isbnLimpio}' porque tiene préstamos registrados.",
                    ex);
            }
        }

        public (int Total, int Disponibles, int Prestados) ObtenerKpisLibros()
        {
            var libros = _repositorio.ObtenerTodos();
            int disponibles = libros.Count(l => l.Disponible);
            int prestados = libros.Count(l => !l.Disponible);
            return (libros.Count, disponibles, prestados);
        }
    }
}