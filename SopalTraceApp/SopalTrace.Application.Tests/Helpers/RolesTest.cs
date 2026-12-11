using System;
using SopalTrace.Domain.Constants;
using SopalTrace.Domain.Entities;

namespace SopalTrace.Application.Tests.Helpers
{
    /// <summary>Lignes AppRole pour les tests : identifiant = position du code dans RolesApp.</summary>
    internal static class RolesTest
    {
        public static AppRole De(string code) =>
            new() { Id = Array.IndexOf(RolesApp.TousLesRolesAutorises, code) + 1, Code = code, Label = code, Active = true };
    }
}
