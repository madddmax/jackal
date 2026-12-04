namespace JackalWebHost2.Exceptions;

public class InvalidMoveException : BusinessException
{
    public override string ErrorMessage => "Неверный ход";

    public override string ErrorCode => ErrorCodes.InvalidMove;
}
