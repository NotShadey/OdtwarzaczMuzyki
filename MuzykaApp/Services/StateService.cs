using System;
using System.IO;
using System.Text.Json;
using MuzykaApp.Models;

namespace MuzykaApp.Services
{
    public class StateService
    {
        private readonly string _folder;
        private readonly string _filePath;
        private readonly JsonSerializerOptions _opts = new(JsonSerializerDefaults.Web) { WriteIndented = true };

        public StateService()
        {
            _folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MuzykaApp");
            _filePath = Path.Combine(_folder, "appstate.json");
        }

        public AppState? Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return null;
                var json = File.ReadAllText(_filePath);
                return JsonSerializer.Deserialize<AppState>(json, _opts);
            }
            catch
            {
                return null;
            }
        }

        public void Save(AppState state)
        {
            try
            {
                if (!Directory.Exists(_folder)) Directory.CreateDirectory(_folder);
                var json = JsonSerializer.Serialize(state, _opts);
                File.WriteAllText(_filePath, json);
            }
            catch
            {
            }
        }
    }
}