using ChoppBook.Infrastructure;
using Npgsql;

namespace ChoppBook.Tests.Unit;

public class ConnectionStringTests
{
    [Fact]
    public void Url_do_postgres_e_convertida_para_o_formato_do_npgsql()
    {
        var result = DependencyInjection.ToNpgsqlConnectionString(
            "postgresql://clube:s%40nha:x@dpg-abc.virginia-postgres.render.com/choppbook?sslmode=require");

        var builder = new NpgsqlConnectionStringBuilder(result);
        Assert.Equal("dpg-abc.virginia-postgres.render.com", builder.Host);
        Assert.Equal(5432, builder.Port);
        Assert.Equal("choppbook", builder.Database);
        Assert.Equal("clube", builder.Username);
        Assert.Equal("s@nha:x", builder.Password);
        Assert.Equal(SslMode.Require, builder.SslMode);
    }

    [Fact]
    public void Url_interna_sem_porta_usa_5432_e_porta_explicita_e_mantida()
    {
        Assert.Equal(5432, new NpgsqlConnectionStringBuilder(
            DependencyInjection.ToNpgsqlConnectionString("postgres://u:p@dpg-abc-a/db")).Port);
        Assert.Equal(6543, new NpgsqlConnectionStringBuilder(
            DependencyInjection.ToNpgsqlConnectionString("postgres://u:p@host:6543/db")).Port);
    }

    [Fact]
    public void Formato_chave_valor_nao_e_alterado()
    {
        const string value = "Host=db;Port=5432;Database=choppbook;Username=u;Password=p";
        Assert.Equal(value, DependencyInjection.ToNpgsqlConnectionString(value));
    }
}
