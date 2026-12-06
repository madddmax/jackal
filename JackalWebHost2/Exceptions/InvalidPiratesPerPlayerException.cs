namespace JackalWebHost2.Exceptions;

public class InvalidPiratesPerPlayerException : BusinessException
{
    public override string ErrorMessage => "Неверное количество пиратов у игрока";

    public override string ErrorCode => ErrorCodes.InvalidPiratesPerPlayer;
}