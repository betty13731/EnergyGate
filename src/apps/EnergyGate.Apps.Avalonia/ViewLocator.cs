using Avalonia.Controls;
using Avalonia.Controls.Templates;
using EnergyGate.Clients.Common.ViewModels;
using System;

namespace EnergyGate.Apps.Avalonia.Client
{
    /// <summary>Находит представление по имени ViewModel и связывает его с контекстом данных.</summary>
    public class ViewLocator : IDataTemplate
    {

        /// <summary>Создает представление для переданной ViewModel.</summary>
        public Control? Build(object? data)
        {
            if (data is null)
                return null;

            var name = data.GetType().FullName!.Replace("ViewModel", "View", StringComparison.Ordinal);
            var type = Type.GetType(name);

            if (type != null)
            {
                var control = (Control)Activator.CreateInstance(type)!;
                control.DataContext = data;
                return control;
            }

            return new TextBlock { Text = "Not Found: " + name };
        }

        public bool Match(object? data)
        {
            return data is ViewModelBase;
        }
    }
}
