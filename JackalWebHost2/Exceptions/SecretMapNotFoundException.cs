namespace JackalWebHost2.Exceptions;

public class SecretMapNotFoundException : BusinessException
{
    public override string ErrorMessage => "Секретная карта не найдена";

    public override string ErrorCode => ErrorCodes.SecretMapNotFound;
}
