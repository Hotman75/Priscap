namespace PrinterApp.Bridge.Contract;

/// <summary>A command the interface can call. The generator reads these to write the TypeScript types.</summary>
public abstract record CommandDescriptor(string Name, Type Request, Type Response);

public sealed record Command<TRequest, TResponse>(string Name)
    : CommandDescriptor(Name, typeof(TRequest), typeof(TResponse));

/// <summary>Something the core tells the interface without being asked.</summary>
public abstract record EventDescriptor(string Name, Type Data);

public sealed record Event<TData>(string Name) : EventDescriptor(Name, typeof(TData));

/// <summary>Request or response without content.</summary>
public sealed record Nothing;
