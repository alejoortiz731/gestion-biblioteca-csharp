using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using SystemBooks.Data;
using SystemBooks.Models;
using SystemBooks.Repositories;

namespace SystemBooks.Services
{
    public class UsuarioService
    {
        private readonly IUsuarioRepository _repositorio;
        private readonly Database? _database;

        public UsuarioService(IUsuarioRepository repositorio, Database? database = null)
        {
            _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
            _database = database;
        }

        public int TotalUsuarios() => _repositorio.ObtenerTodos().Count;

        public int ContarUsuariosActivos() =>
            _repositorio.ObtenerTodos().Count(u => u.Activo);

        public int ContarUsuariosInactivos() =>
            _repositorio.ObtenerTodos().Count(u => !u.Activo);

        public long RegistrarUsuario(string documento, string nombre, string email = "")
        {
            if (string.IsNullOrWhiteSpace(documento))
                throw new ArgumentException("El documento del usuario es obligatorio.", nameof(documento));

            if (string.IsNullOrWhiteSpace(nombre))
                throw new ArgumentException("El nombre del usuario es obligatorio.", nameof(nombre));

            var usuario = new Usuario(documento.Trim(), nombre.Trim(), (email ?? string.Empty).Trim())
            {
                Activo = true
            };

            return _repositorio.Crear(usuario);
        }

        public bool AgregarUsuario(Usuario usuario)
        {
            if (usuario is null) throw new ArgumentNullException(nameof(usuario));
            if (string.IsNullOrWhiteSpace(usuario.Documento))
                throw new ArgumentException("El documento del usuario es obligatorio.");
            if (string.IsNullOrWhiteSpace(usuario.Nombre))
                throw new ArgumentException("El nombre del usuario es obligatorio.");

            return _repositorio.Crear(usuario) > 0;
        }

        public IReadOnlyList<Usuario> ObtenerTodos() => _repositorio.ObtenerTodos();

        public Usuario? BuscarPorDocumento(string documento)
        {
            if (string.IsNullOrWhiteSpace(documento)) return null;
            return _repositorio.ObtenerPorDocumento(documento.Trim());
        }

        public IReadOnlyList<Usuario> BuscarPorNombre(string nombre)
        {
            if (string.IsNullOrWhiteSpace(nombre)) return Array.Empty<Usuario>();
            string filtro = nombre.Trim().ToLowerInvariant();
            return _repositorio.ObtenerTodos()
                .Where(u => u.Nombre.ToLowerInvariant().Contains(filtro))
                .ToList();
        }

        public IReadOnlyList<Usuario> BuscarPorDocumentoONombre(string criterio)
        {
            if (string.IsNullOrWhiteSpace(criterio)) return Array.Empty<Usuario>();
            string filtro = criterio.Trim().ToLowerInvariant();

            return _repositorio.ObtenerTodos()
                .Where(u => u.Documento.ToLowerInvariant().Contains(filtro) ||
                            u.Nombre.ToLowerInvariant().Contains(filtro))
                .ToList();
        }

        public IReadOnlyList<Usuario> OrdenarPorNombre() =>
            _repositorio.ObtenerTodos()
                .OrderBy(u => u.Nombre, StringComparer.OrdinalIgnoreCase)
                .ToList();

        public bool ActualizarUsuario(string documentoActual, string nuevoDocumento, string nuevoNombre, string nuevoEmail, bool activo)
        {
            var existente = BuscarPorDocumento(documentoActual)
                ?? throw new KeyNotFoundException($"No existe un usuario con documento '{documentoActual}'.");

            if (string.IsNullOrWhiteSpace(nuevoNombre))
                throw new ArgumentException("El nombre no puede estar vacío.", nameof(nuevoNombre));

            var actualizado = new Usuario(
                string.IsNullOrWhiteSpace(nuevoDocumento) ? existente.Documento : nuevoDocumento.Trim(),
                nuevoNombre.Trim(),
                (nuevoEmail ?? string.Empty).Trim()
            )
            {
                Activo = activo
            };

            return _repositorio.Actualizar(actualizado, existente.Documento);
        }

        public bool EliminarUsuarioPorId(long id)
        {
            try
            {
                return _repositorio.Eliminar(id);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new InvalidOperationException(
                    $"No se puede eliminar el usuario con ID {id} porque tiene préstamos registrados.",
                    ex);
            }
        }

        public bool EliminarUsuarioPorDocumento(string documento)
        {
            if (string.IsNullOrWhiteSpace(documento) || _database is null) return false;

            string docLimpio = documento.Trim();

            try
            {
                using var connection = _database.GetConnection();
                using var command = connection.CreateCommand();
                command.CommandText = "DELETE FROM usuarios WHERE documento = $documento;";
                command.Parameters.AddWithValue("$documento", docLimpio);
                return command.ExecuteNonQuery() > 0;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
            {
                throw new InvalidOperationException(
                    $"No se puede eliminar el usuario con documento '{docLimpio}' porque tiene préstamos registrados.",
                    ex);
            }
        }

        public (int Total, int Activos, int Inactivos) ObtenerKpisUsuarios()
        {
            var usuarios = _repositorio.ObtenerTodos();
            int activos = usuarios.Count(u => u.Activo);
            int inactivos = usuarios.Count(u => !u.Activo);
            return (usuarios.Count, activos, inactivos);
        }
    }
}