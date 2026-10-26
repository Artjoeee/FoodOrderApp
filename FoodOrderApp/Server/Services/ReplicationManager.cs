
using Microsoft.Data.SqlClient;

namespace Server.Services;

public enum InstanceState
{
    AVAILABLE,
    UNAVAILABLE
}

public class ReplicationManager
{
    private readonly string _primaryConnectionString;
    private readonly string _replicaConnectionString;
    private readonly SemaphoreSlim _sync = new(1, 1);

    private bool _primaryForcedUnavailable;
    private bool _replicaForcedUnavailable;

    public InstanceState PrimaryState { get; private set; }
        = InstanceState.AVAILABLE;

    public InstanceState ReplicaState { get; private set; }
        = InstanceState.AVAILABLE;

    public bool IsFailoverActive { get; private set; }

    public event Action<string>? Log;

    public ReplicationManager(
        string primaryConnectionString,
        string replicaConnectionString)
    {
        _primaryConnectionString = primaryConnectionString;
        _replicaConnectionString = replicaConnectionString;
    }

    private void WriteLog(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        Console.WriteLine(line);
        Log?.Invoke(line);
    }

    private async Task<bool> CheckDatabaseAsync(
        string connectionString,
        bool forcedUnavailable)
    {
        if (forcedUnavailable)
            return false;

        try
        {
            await using var connection =
                new SqlConnection(connectionString);

            await connection.OpenAsync();

            await using var command = new SqlCommand(
                "SELECT 1", connection);

            await command.ExecuteScalarAsync();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task CheckAvailabilityAsync()
    {
        PrimaryState =
            await CheckDatabaseAsync(
                _primaryConnectionString,
                _primaryForcedUnavailable)
            ? InstanceState.AVAILABLE
            : InstanceState.UNAVAILABLE;

        ReplicaState =
            await CheckDatabaseAsync(
                _replicaConnectionString,
                _replicaForcedUnavailable)
            ? InstanceState.AVAILABLE
            : InstanceState.UNAVAILABLE;

        WriteLog(
            $"Primary: {PrimaryState}; Replica: {ReplicaState}");
    }

    public async Task<int> GetAvailableQuantityAsync(int dishId)
    {
        await CheckAvailabilityAsync();

        string? connectionString = GetActiveConnectionString();

        if (connectionString == null)
            throw new InvalidOperationException(
                "Primary и Replica недоступны.");

        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT AvailableQuantity FROM Dishes WHERE Id = @DishId",
            connection);

        command.Parameters.AddWithValue("@DishId", dishId);

        object? result = await command.ExecuteScalarAsync();

        if (result == null || result == DBNull.Value)
            throw new InvalidOperationException(
                $"Блюдо с Id={dishId} не найдено.");

        return Convert.ToInt32(result);
    }


    public async Task<bool> DecreaseQuantityAsync(int dishId)
    {
        await _sync.WaitAsync();

        try
        {
            await CheckAvailabilityAsync();

            string? activeConnection = GetActiveConnectionString();

            if (activeConnection == null)
            {
                WriteLog(
                    "ОШИБКА: обе базы недоступны; изменение невозможно.");
                return false;
            }

            int quantity;

            // Изменяем количество в активной базе.
            await using (var connection =
                new SqlConnection(activeConnection))
            {
                await connection.OpenAsync();

                await using var transaction =
                    await connection.BeginTransactionAsync();

                try
                {
                    await using var command = new SqlCommand(
                        """
                    UPDATE Dishes
                    SET AvailableQuantity = AvailableQuantity - 1
                    WHERE Id = @DishId
                      AND AvailableQuantity > 0;
                    """,
                        connection,
                        (SqlTransaction)transaction);

                    command.Parameters.AddWithValue("@DishId", dishId);

                    int affected = await command.ExecuteNonQueryAsync();

                    if (affected == 0)
                    {
                        await transaction.RollbackAsync();

                        WriteLog(
                            $"Блюдо {dishId} не найдено или порций нет.");

                        return false;
                    }

                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }

                await using var readCommand = new SqlCommand(
                    "SELECT AvailableQuantity FROM Dishes WHERE Id = @DishId",
                    connection);

                readCommand.Parameters.AddWithValue("@DishId", dishId);

                object? result = await readCommand.ExecuteScalarAsync();

                if (result == null || result == DBNull.Value)
                {
                    throw new InvalidOperationException(
                        $"Не удалось прочитать количество блюда {dishId}.");
                }

                quantity = Convert.ToInt32(result);
            }

            WriteLog(
                $"Количество блюда {dishId} в активной базе: {quantity}.");

            // Если активна Primary, копируем изменение в Replica.
            if (activeConnection == _primaryConnectionString)
            {
                await WriteQuantityAsync(
                    _replicaConnectionString,
                    dishId,
                    quantity);

                WriteLog(
                    $"Репликация успешна: блюдо {dishId}, количество {quantity}.");
            }
            else
            {
                WriteLog(
                    $"Failover: изменение выполнено в Replica. Количество: {quantity}.");
            }

            return true;
        }
        catch (Exception ex)
        {
            WriteLog($"Ошибка изменения/репликации: {ex.Message}");
            return false;
        }
        finally
        {
            _sync.Release();
        }
    }


    private string? GetActiveConnectionString()
    {
        if (PrimaryState == InstanceState.AVAILABLE &&
            !IsFailoverActive)
        {
            return _primaryConnectionString;
        }

        if (ReplicaState == InstanceState.AVAILABLE)
        {
            IsFailoverActive = true;
            WriteLog("FAILOVER: активной базой стала Replica.");
            return _replicaConnectionString;
        }

        return null;
    }

    private static async Task<int> ReadQuantityAsync(
        string connectionString,
        int dishId)
    {
        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        await using var command = new SqlCommand(
            "SELECT AvailableQuantity FROM Dishes WHERE Id = @DishId",
            connection);

        command.Parameters.AddWithValue("@DishId", dishId);

        object? result = await command.ExecuteScalarAsync();

        if (result == null || result == DBNull.Value)
            throw new InvalidOperationException("Блюдо не найдено.");

        return Convert.ToInt32(result);
    }

    private static async Task WriteQuantityAsync(
        string connectionString,
        int dishId,
        int quantity)
    {
        await using var connection =
            new SqlConnection(connectionString);

        await connection.OpenAsync();

        await using var command = new SqlCommand(
            """
            UPDATE Dishes
            SET AvailableQuantity = @Quantity
            WHERE Id = @DishId;
            """,
            connection);

        command.Parameters.AddWithValue("@Quantity", quantity);
        command.Parameters.AddWithValue("@DishId", dishId);

        int affected = await command.ExecuteNonQueryAsync();

        if (affected == 0)
            throw new InvalidOperationException(
                $"Не удалось синхронизировать блюдо {dishId}.");
    }

    public async Task SimulatePrimaryFailureAsync()
    {
        _primaryForcedUnavailable = true;
        await CheckAvailabilityAsync();

        if (ReplicaState == InstanceState.AVAILABLE)
        {
            IsFailoverActive = true;
            WriteLog("Primary отказал. Переключение на Replica выполнено.");
        }
        else
        {
            WriteLog("ОШИБКА: Primary отказал, Replica недоступна.");
        }
    }

    public async Task SimulateReplicaFailureAsync()
    {
        _replicaForcedUnavailable = true;
        await CheckAvailabilityAsync();
        WriteLog("Имитация отказа Replica включена.");
    }

    public async Task RecoverPrimaryAsync()
    {
        _primaryForcedUnavailable = false;
        await CheckAvailabilityAsync();

        if (PrimaryState != InstanceState.AVAILABLE)
        {
            WriteLog("Восстановление Primary не удалось.");
            return;
        }

        if (ReplicaState == InstanceState.AVAILABLE &&
            IsFailoverActive)
        {
            try
            {
                await SyncQuantitiesAsync(
                    _replicaConnectionString,
                    _primaryConnectionString);

                IsFailoverActive = false;

                WriteLog(
                    "Recovery завершён: Primary синхронизирован с Replica.");
            }
            catch (Exception ex)
            {
                WriteLog($"Ошибка синхронизации: {ex.Message}");
            }
        }
        else
        {
            WriteLog("Primary доступен; синхронизация не потребовалась.");
        }
    }

    public async Task RecoverReplicaAsync()
    {
        _replicaForcedUnavailable = false;
        await CheckAvailabilityAsync();

        if (ReplicaState != InstanceState.AVAILABLE)
        {
            WriteLog("Восстановление Replica не удалось.");
            return;
        }

        string source = IsFailoverActive
            ? _replicaConnectionString
            : _primaryConnectionString;

        string target = IsFailoverActive
            ? _primaryConnectionString
            : _replicaConnectionString;

        try
        {
            await SyncQuantitiesAsync(source, target);
            WriteLog("Replica восстановлена и синхронизирована.");
        }
        catch (Exception ex)
        {
            WriteLog($"Ошибка синхронизации Replica: {ex.Message}");
        }
    }

    private static async Task SyncQuantitiesAsync(
        string sourceConnectionString,
        string targetConnectionString)
    {
        var quantities = new Dictionary<int, int>();

        await using (var connection =
            new SqlConnection(sourceConnectionString))
        {
            await connection.OpenAsync();

            await using var command = new SqlCommand(
                "SELECT Id, AvailableQuantity FROM Dishes",
                connection);

            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                quantities[reader.GetInt32(0)] = reader.GetInt32(1);
            }
        }

        await using var targetConnection =
            new SqlConnection(targetConnectionString);

        await targetConnection.OpenAsync();

        await using var transaction =
            await targetConnection.BeginTransactionAsync();

        try
        {
            foreach (var item in quantities)
            {
                await using var command = new SqlCommand(
                    """
                    UPDATE Dishes
                    SET AvailableQuantity = @Quantity
                    WHERE Id = @DishId;
                    """,
                    targetConnection,
                    (SqlTransaction)transaction);

                command.Parameters.AddWithValue(
                    "@Quantity", item.Value);

                command.Parameters.AddWithValue(
                    "@DishId", item.Key);

                int affected = await command.ExecuteNonQueryAsync();

                if (affected == 0)
                    throw new InvalidOperationException(
                        $"Блюдо {item.Key} отсутствует в целевой базе.");
            }

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }
}
