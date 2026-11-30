using System.Collections.Generic;
using SystemBooks.Models;

namespace SystemBooks.Repositories
{
    public interface IUsuarioRepository
    {
        long Crear(Usuario usuario);
        IReadOnlyList<Usuario> ObtenerTodos();
        Usuario? ObtenerPorId(long id);
        Usuario? ObtenerPorDocumento(string documento);
        bool Actualizar(Usuario usuario, string? documentoAnterior = null);
        bool Eliminar(long id);
    }
}