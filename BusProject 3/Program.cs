using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// ===================================================================
// 1. ІНТЕРФЕЙСИ ТА ЛОГУВАННЯ
// ===================================================================

// Інтерфейс для системи логування
public interface ILogger
{
    void LogInfo(string message);
    void LogWarning(string message);
    void LogError(string message);
}

// Реалізація логера, що пише і в консоль, і в файл
public class FileLogger : ILogger
{
    private readonly string _logFilePath;

    public FileLogger(string logFilePath)
    {
        _logFilePath = logFilePath;
        File.AppendAllText(_logFilePath, $"\n[{DateTime.Now}] --- ЗАПУСК СИСТЕМИ ---\n");
    }

    public void LogInfo(string message) => WriteLog("INFO", message);
    public void LogWarning(string message) => WriteLog("WARN", message);
    public void LogError(string message) => WriteLog("ERROR", message);

    private void WriteLog(string level, string message)
    {
        string logEntry = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}";
        Console.WriteLine(logEntry);
        File.AppendAllText(_logFilePath, logEntry + Environment.NewLine);
    }
}

// Інтерфейс пасажира
public interface IPassenger
{
    string Name { get; }
    bool HasPaid { get; }
    bool HasBaggage { get; }
    Ticket? CurrentTicket { get; }
    
    decimal CalculateFare(decimal baseFare);
    string GetCategoryName();
    decimal GetBaggageFee();
    void Pay(Ticket ticket);
    void DisplayInfo(ILogger logger);
}

// ===================================================================
// 2. БАЗОВИЙ АБСТРАКТНИЙ КЛАС ПАСАЖИРА
// ===================================================================
public abstract class Passenger : IPassenger
{
    private string _name = string.Empty;

    public string Name
    {
        get => _name;
        protected set
        {
            _name = string.IsNullOrWhiteSpace(value) ? "Невідомий пасажир" : value.Trim();
        }
    }

    public bool HasPaid { get; private set; }
    public bool HasBaggage { get; }
    public Ticket? CurrentTicket { get; private set; }

    protected Passenger(string name, bool hasBaggage = false)
    {
        Name = name;
        HasBaggage = hasBaggage;
        HasPaid = false;
        CurrentTicket = null;
    }

    public abstract decimal CalculateFare(decimal baseFare);
    public abstract string GetCategoryName();

    public decimal GetBaggageFee() => HasBaggage ? 20m : 0m;

    public void Pay(Ticket ticket)
    {
        CurrentTicket = ticket;
        HasPaid = true;
    }

    public virtual void DisplayInfo(ILogger logger)
    {
        string status = (HasPaid && CurrentTicket != null) 
            ? $"Оплачено ({CurrentTicket.Price:F2} грн)" 
            : "Не оплачено";
        string baggageInfo = HasBaggage ? " | 🧳 З багажем (+20 грн)" : "";
        
        logger.LogInfo($"[Пасажир] {Name} | Категорія: {GetCategoryName()}{baggageInfo} | Статус: {status}");
    }
}

// ===================================================================
// 3. КЛАСИ-НАЩАДКИ ПАСАЖИРІВ
// ===================================================================
public class StandardPassenger : Passenger
{
    public StandardPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => baseFare + GetBaggageFee();
    public override string GetCategoryName() => "Звичайний";
}

public class StudentPassenger : Passenger
{
    public StudentPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => (baseFare * 0.5m) + GetBaggageFee();
    public override string GetCategoryName() => "Студентський (-50%)";
}

public class SeniorPassenger : Passenger
{
    public SeniorPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => 0m + GetBaggageFee();
    public override string GetCategoryName() => "Пільговий (безкоштовно)";
}

// ===================================================================
// 4. КЛАС КВИТКА
// ===================================================================
public class Ticket
{
    public string PassengerName { get; }
    public decimal Price { get; }
    public string TariffType { get; }
    public DateTime IssuedAt { get; }

    public Ticket(string passengerName, decimal price, string tariffType)
    {
        PassengerName = passengerName;
        Price = price < 0 ? 0 : price;
        TariffType = tariffType;
        IssuedAt = DateTime.Now;
    }
}

// ===================================================================
// 5. КЛАС ЗУПИНКИ
// ===================================================================
public class BusStop
{
    public string Name { get; }
    private readonly Queue<IPassenger> _waitingQueue = new();

    public BusStop(string name)
    {
        Name = string.IsNullOrWhiteSpace(name) ? "Невідома зупинка" : name.Trim();
    }

    public void AddPassenger(IPassenger passenger) => _waitingQueue.Enqueue(passenger);
    public bool HasPassengers => _waitingQueue.Count > 0;
    public IPassenger GetNextPassenger() => _waitingQueue.Dequeue();
}

// ===================================================================
// 6. КЛАС АВТОБУСА (з інжектованим логером)
// ===================================================================
public class Bus
{
    private readonly List<IPassenger> _passengers = new();
    private readonly List<Ticket> _ticketHistory = new();
    private decimal _revenue;
    private readonly ILogger _logger; // Додано логер

    public int Capacity { get; }
    public decimal BaseFare { get; }
    public decimal Revenue => _revenue;
    public int TotalPassengersServed => _ticketHistory.Count;
    public IReadOnlyList<IPassenger> Passengers => _passengers.AsReadOnly();
    public BusStop? CurrentStop { get; private set; } 

    // Логер передається через конструктор (Dependency Injection)
    public Bus(int capacity, decimal baseFare, ILogger logger)
    {
        Capacity = capacity > 0 ? capacity : 10;
        BaseFare = baseFare >= 0 ? baseFare : 0m;
        _revenue = 0m;
        _logger = logger;
    }

    private Ticket IssueTicket(IPassenger passenger)
    {
        decimal price = passenger.CalculateFare(BaseFare);
        return new Ticket(passenger.Name, price, passenger.GetCategoryName());
    }

    public void ArriveAtStop(BusStop stop)
    {
        CurrentStop = stop;
        _logger.LogInfo($"🚌 Автобус прибув на зупинку: \"{CurrentStop.Name}\"");
    }

    public bool Board(IPassenger passenger)
    {
        if (_passengers.Count >= Capacity)
        {
            _logger.LogWarning($"❌ {passenger.Name}: автобус переповнений! (Місць: {_passengers.Count}/{Capacity})");
            return false;
        }

        Ticket ticket = IssueTicket(passenger);
        passenger.Pay(ticket);
        _passengers.Add(passenger);
        _ticketHistory.Add(ticket);
        _revenue += ticket.Price;

        _logger.LogInfo($"✅ {passenger.Name} сів у автобус. Видано квиток: {ticket.Price:F2} грн ({ticket.TariffType}).");
        return true;
    }

    public void Exit(string passengerName)
    {
        var passenger = _passengers.FirstOrDefault(p => p.Name.Equals(passengerName, StringComparison.OrdinalIgnoreCase));
        if (passenger == null)
        {
            _logger.LogWarning($"⚠️ Пасажир '{passengerName}' не знайдений у салоні.");
            return;
        }

        _passengers.Remove(passenger);
        _logger.LogInfo($"🚪 {passenger.Name} вийшов(-ла) з автобуса.");
    }

    public void InspectPassengers()
    {
        _logger.LogInfo("👮 [КОНТРОЛЬ] Контролер зайшов у салон для перевірки квитків...");
        if (_passengers.Count == 0)
        {
            _logger.LogInfo("Салон порожній, перевіряти нікого.");
            return;
        }

        int validCount = 0;
        foreach (var passenger in _passengers)
        {
            if (passenger.HasPaid && passenger.CurrentTicket != null)
            {
                _logger.LogInfo($"🟢 {passenger.Name} — квиток дійсний ({passenger.CurrentTicket.TariffType}).");
                validCount++;
            }
            else
            {
                _logger.LogError($"🔴 {passenger.Name} — КВИТОК ВІДСУТНІЙ! Виписано штраф.");
            }
        }
        _logger.LogInfo($"Перевірку завершено: {validCount}/{_passengers.Count} пасажирів з квитками.");
    }

    public void DisplayStatus()
    {
        _logger.LogInfo($"--- Стан автобуса --- Пасажирів: {_passengers.Count}/{Capacity} | Виручка: {_revenue:F2} грн");
        foreach (var p in _passengers) p.DisplayInfo(_logger);
    }
}

// ===================================================================
// 7. ГОЛОВНИЙ КЛАС
// ===================================================================
public class Program
{
    public static void Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.InputEncoding = System.Text.Encoding.UTF8;

        // Ініціалізація логера
        ILogger logger = new FileLogger("bus_log.txt");
        logger.LogInfo("=== Симулятор Автобуса (Лабораторна №3: Інтерфейси, Логування, Тестування) ===");
        
        int capacity = ReadInt("Введіть місткість автобуса: ");
        decimal baseFare = ReadDecimal("Введіть базову вартість квитка (грн): ");
        
        Bus bus = new Bus(capacity, baseFare, logger);

        while (true)
        {
            Console.WriteLine("\nВведіть назву наступної зупинки (або 'кінець' для завершення): ");
            string stopName = Console.ReadLine()?.Trim() ?? "";
            
            if (string.IsNullOrEmpty(stopName)) continue;
            if (stopName.ToLower() == "кінець") break;

            BusStop currentStop = new BusStop(stopName);
            bus.ArriveAtStop(currentStop);

            if (bus.Passengers.Count > 0)
            {
                Console.WriteLine("\nХто хоче вийти? (імена через кому або Enter):");
                string exitNames = Console.ReadLine()?.Trim() ?? "";
                if (!string.IsNullOrEmpty(exitNames))
                {
                    foreach (var name in exitNames.Split(','))
                    {
                        bus.Exit(name.Trim());
                    }
                }
            }

            int peopleWaiting = ReadInt("\nСкільки людей чекає на зупинці?: ");
            for (int i = 0; i < peopleWaiting; i++)
            {
                Console.WriteLine($"\n--- Пасажир {i + 1} ---");
                IPassenger passenger = ReadPassengerInput();
                currentStop.AddPassenger(passenger);
            }

            while (currentStop.HasPassengers)
            {
                bus.Board(currentStop.GetNextPassenger());
            }

            Console.Write("\nПеревірка контролером? (1 - так, 0 - ні): ");
            if (Console.ReadLine()?.Trim() == "1") bus.InspectPassengers();

            bus.DisplayStatus();
        }

        logger.LogInfo($"[Маршрут завершено] Загальний виторг: {bus.Revenue:F2} грн. Перевезено: {bus.TotalPassengersServed} осіб.");
    }

    private static IPassenger ReadPassengerInput()
    {
        Console.Write("Ім'я: ");
        string name = Console.ReadLine()?.Trim() ?? "Невідомий";

        Console.Write("Багаж? (1 - так, 0 - ні): ");
        bool hasBaggage = Console.ReadLine()?.Trim() == "1";

        while (true)
        {
            Console.WriteLine("Категорія: 1 - Звичайний, 2 - Студент, 3 - Пільговик");
            Console.Write("Вибір: ");
            switch (Console.ReadLine()?.Trim())
            {
                case "1": return new StandardPassenger(name, hasBaggage);
                case "2": return new StudentPassenger(name, hasBaggage);
                case "3": return new SeniorPassenger(name, hasBaggage);
                default: Console.WriteLine("❌ Некоректний вибір!\n"); break;
            }
        }
    }

    private static int ReadInt(string message)
    {
        int result;
        while (true)
        {
            Console.Write(message);
            if (int.TryParse(Console.ReadLine(), out result) && result >= 0) return result;
        }
    }

    private static decimal ReadDecimal(string message)
    {
        decimal result;
        while (true)
        {
            Console.Write(message);
            if (decimal.TryParse(Console.ReadLine()?.Replace('.', ','), out result) && result >= 0) return result;
        }
    }
}