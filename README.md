# FleetOps

FleetOps is a native Windows desktop application built with C#, .NET, WPF, MVVM, and SQLite. It is designed for offline-first fleet operations and can be published as a single portable `.exe`.

## Tech Stack

- C#
- .NET 9
- WPF (XAML)
- SQLite (`Microsoft.Data.Sqlite`)
- MVVM with `ObservableCollection`

## Project Structure

```text
FleetOps.csproj
App.xaml
App.xaml.cs
MainWindow.xaml
MainWindow.xaml.cs
Infrastructure/
  ObservableObject.cs
  RelayCommand.cs
  AsyncRelayCommand.cs
Models/
  Booking.cs
  ConflictItem.cs
  Customer.cs
  DashboardSnapshot.cs
  Driver.cs
  Invoice.cs
  MonthlyRevenuePoint.cs
  NavigationItem.cs
  Payment.cs
  PricingSettings.cs
  Quote.cs
  SearchResult.cs
  Trip.cs
  TripStop.cs
  Vehicle.cs
Resources/
  Theme.xaml
Services/
  CsvExportService.cs
  FleetOpsDataService.cs
ViewModels/
  CustomersViewModel.cs
  DashboardViewModel.cs
  DispatchViewModel.cs
  DriversViewModel.cs
  InvoicesViewModel.cs
  MainWindowViewModel.cs
  QuotesViewModel.cs
  SettingsViewModel.cs
  TripsViewModel.cs
  VehiclesViewModel.cs
  ViewModelBase.cs
Views/
  CustomersView.xaml
  CustomersView.xaml.cs
  DashboardView.xaml
  DashboardView.xaml.cs
  DispatchView.xaml
  DispatchView.xaml.cs
  DriversView.xaml
  DriversView.xaml.cs
  InvoicesView.xaml
  InvoicesView.xaml.cs
  QuotesView.xaml
  QuotesView.xaml.cs
  SettingsView.xaml
  SettingsView.xaml.cs
  TripsView.xaml
  TripsView.xaml.cs
  VehiclesView.xaml
  VehiclesView.xaml.cs
```

## Features Included

- Dashboard metrics and lightweight revenue chart
- Quote pricing engine with real-time totals
- Customer management with quote and booking history
- Dispatch board with driver and vehicle conflict detection
- Trip management with multiple stops
- Driver schedules
- Vehicle management
- Invoices and payment tracking
- Pricing/settings management
- Global search across core records
- CSV export to `Exports/`
- SQLite database stored next to the executable as `FleetOps.db`

## Build

Use the exact publish command below on a machine with the .NET SDK installed:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

The project file already includes:

- `SelfContained=true`
- `PublishSingleFile=true`
- `RuntimeIdentifier=win-x64`
- `IncludeNativeLibrariesForSelfExtract=true`

## Output

After publish, the portable executable will be under:

```text
bin/Release/net9.0-windows10.0.19041.0/win-x64/publish/
```

Launch `FleetOps.exe` by double-clicking it on Windows.
