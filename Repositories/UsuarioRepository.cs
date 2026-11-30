using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public class UsuarioRepository : IUsuarioRepository
    {
        private readonly Database _database;

        public UsuarioRepository(Database database)
        {
            _database = database ?? throw new ArgumentNullException(nameof(database));
        }

        public long Crear(Usuario usuario)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                INSERT INTO usuarios (documento, nombre, email, activo)
                VALUES ($documento, $nombre, $email, $activo)
                RETURNING id;
            ";

            command.Parameters.AddWithValue("$documento", usuario.Documento.Trim());
            command.Parameters.AddWithValue("$nombre", usuario.Nombre.Trim());
            command.Parameters.AddWithValue("$email", (usuario.Email ?? string.Empty).Trim());
            command.Parameters.AddWithValue("$activo", usuario.Activo ? 1 : 0);

            object? result = command.ExecuteScalar();
            return result is null || result == DBNull.Value ? 0L : Convert.ToInt64(result);
        }

        public IReadOnlyList<Usuario> ObtenerTodos()
        {
            var usuarios = new List<Usuario>();

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, documento, nombre, email, activo
                FROM usuarios
                ORDER BY id ASC;
            ";

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                usuarios.Add(MapearUsuario(reader));
            }

            return usuarios;
        }

        public Usuario? ObtenerPorId(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, documento, nombre, email, activo
                FROM usuarios
                WHERE id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            using var reader = command.ExecuteReader();
            return reader.Read() ? MapearUsuario(reader) : null;
        }

        public Usuario? ObtenerPorDocumento(string documento)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                SELECT id, documento, nombre, email, activo
                FROM usuarios
                WHERE documento = $documento;
            ";

            command.Parameters.AddWithValue("$documento", documento.Trim());

            using var reader = command.ExecuteReader();
            return reader.Read() ? MapearUsuario(reader) : null;
        }

        public bool Actualizar(Usuario usuario, string? documentoAnterior = null)
        {
            string claveBusqueda = string.IsNullOrWhiteSpace(documentoAnterior)
                ? usuario.Documento.Trim()
                : documentoAnterior.Trim();

            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                UPDATE usuarios
                SET documento = $documento,
                    nombre = $nombre,
                    email = $email,
                    activo = $activo
                WHERE documento = $documentoOriginal;
            ";

            command.Parameters.AddWithValue("$documento", usuario.Documento.Trim());
            command.Parameters.AddWithValue("$nombre", usuario.Nombre.Trim());
            command.Parameters.AddWithValue("$email", (usuario.Email ?? string.Empty).Trim());
            command.Parameters.AddWithValue("$activo", usuario.Activo ? 1 : 0);
            command.Parameters.AddWithValue("$documentoOriginal", claveBusqueda);

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        public bool Eliminar(long id)
        {
            using var connection = _database.GetConnection();
            using var command = connection.CreateCommand();

            command.CommandText = @"
                DELETE FROM usuarios
                WHERE id = $id;
            ";

            command.Parameters.AddWithValue("$id", id);

            int filas = command.ExecuteNonQuery();
            return filas > 0;
        }

        private static Usuario MapearUsuario(SqliteDataReader reader)
        {
            int emailOrdinal = reader.GetOrdinal("email");
            return new Usuario
            {
                Documento = reader.GetString(reader.GetOrdinal("documento")),
                Nombre = reader.GetString(reader.GetOrdinal("nombre")),
                Email = reader.IsDBNull(emailOrdinal) ? string.Empty : reader.GetString(emailOrdinal),
                Activo = reader.GetInt32(reader.GetOrdinal("activo")) == 1
            };
        }
    }
}