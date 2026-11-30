using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public class LibroRepository : ILibroRepository
    {
        private readonly Database _database;

        public LibroRepository(Database database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public long Crear(Libro libro)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO libros (isbn, titulo, autor, anio, disponible)
                VALUES ($isbn, $titulo, $autor, $anio, $disponible)
                RETURNING id;
            ";

            command.Parameters.AddWithValue("$isbn", libro.Isbn.Trim());
            command.Parameters.AddWithValue("$titulo", libro.Titulo.Trim());
            command.Parameters.AddWithValue("$autor", libro.Autor.Trim());
            command.Parameters.AddWithValue("$anio", libro.AnioPublicacion);
            command.Parameters.AddWithValue("$disponible", libro.Disponible ? 1 : 0);

            object? result = command.ExecuteScalar();
            return result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
        }

        public IReadOnlyList<Libro> ObtenerTodos()
        {
            var libros = new List<Libro>();

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, isbn, titulo, autor, anio, disponible
                FROM libros
                ORDER BY id ASC;
            ";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                libros.Add(MapearLibro(reader));
            }

            return libros;
        }

        public Libro? ObtenerPorId(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, isbn, titulo, autor, anio, disponible
                FROM libros
                WHERE id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            using var reader = command.ExecuteReader();
            return reader.Read() ? MapearLibro(reader) : null;
        }

        public Libro? ObtenerPorIsbn(string isbn)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, isbn, titulo, autor, anio, disponible
                FROM libros
                WHERE isbn = $isbn;
            ";

            command.Parameters.AddWithValue("$isbn", isbn.Trim());

            using var reader = command.ExecuteReader();
            return reader.Read() ? MapearLibro(reader) : null;
        }

        public bool Actualizar(Libro libro, string? isbnAnterior = null)
        {
            string claveBusqueda = string.IsNullOrWhiteSpace(isbnAnterior) ? libro.Isbn.Trim() : isbnAnterior.Trim();

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE libros
                SET isbn = $isbn,
                    titulo = $titulo,
                    autor = $autor,
                    anio = $anio,
                    disponible = $disponible
                WHERE isbn = $isbnOriginal;
            ";

            command.Parameters.AddWithValue("$isbn", libro.Isbn.Trim());
            command.Parameters.AddWithValue("$titulo", libro.Titulo.Trim());
            command.Parameters.AddWithValue("$autor", libro.Autor.Trim());
            command.Parameters.AddWithValue("$anio", libro.AnioPublicacion);
            command.Parameters.AddWithValue("$disponible", libro.Disponible ? 1 : 0);
            command.Parameters.AddWithValue("$isbnOriginal", claveBusqueda);

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        public bool Eliminar(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM libros
                WHERE id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        private static Libro MapearLibro(SqliteDataReader reader)
        {
            return new Libro
            {
                Isbn = reader.GetString(reader.GetOrdinal("isbn")),
                Titulo = reader.GetString(reader.GetOrdinal("titulo")),
                Autor = reader.GetString(reader.GetOrdinal("autor")),
                AnioPublicacion = reader.GetInt32(reader.GetOrdinal("anio")),
                Disponible = reader.GetInt32(reader.GetOrdinal("disponible")) == 1
            };
        }
    }
}