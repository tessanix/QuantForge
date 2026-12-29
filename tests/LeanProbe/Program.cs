using System;
using QuantConnect.Algorithm;
using QuantConnect.Indicators;

Console.WriteLine($"{Environment.Version} / {typeof(QCAlgorithm).Assembly.FullName}");
var average = new SimpleMovingAverage(2);
average.Update(new DateTime(2026, 1, 2), 10m);
average.Update(new DateTime(2026, 1, 5), 14m);
if (!average.IsReady || average.Current.Value != 12m)
    throw new InvalidOperationException("Unexpected SMA");
Console.WriteLine($"SMA = {average.Current.Value}");
