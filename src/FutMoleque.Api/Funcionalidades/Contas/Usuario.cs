using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public class Usuario : IdentityUser<Guid>
{
    public string Nome { get; set; } = "";

    public PerfilResposta ComoPerfil() => new(Id, Nome, Email!);
}
