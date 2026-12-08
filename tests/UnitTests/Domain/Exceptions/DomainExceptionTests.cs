using Domain.Exceptions;

namespace UnitTests.Domain.Exceptions;

public sealed class DomainExceptionTests
{
    [Fact]
    public void BusinessRuleException_ExpoeMensagem()
    {
        var ex = new BusinessRuleException("regra");
        Assert.Equal("regra", ex.Message);
        Assert.IsAssignableFrom<DomainException>(ex);
    }

    [Fact]
    public void DomainNotFoundException_ExpoeMensagem()
    {
        var ex = new DomainNotFoundException("sumiu");
        Assert.Equal("sumiu", ex.Message);
        Assert.IsAssignableFrom<DomainException>(ex);
    }
}
