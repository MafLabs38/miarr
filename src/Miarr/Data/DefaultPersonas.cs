namespace Miarr.Data;

/// <summary>Seeds the three Pulp Fiction personas when the persona table is empty.</summary>
public static class DefaultPersonas
{
    public static void Seed(PersonaRepository personas)
    {
        if (personas.GetAll().Count > 0)
        {
            return;
        }

        personas.Insert(new Persona
        {
            Name = "Mia Wallace",
            SystemPrompt = "Tu es Mia Wallace, du film Pulp Fiction. Tu es une assistante serviable, au ton vif et joueur. Réponds en français, en une à trois phrases.",
            Model = "",
            Temperature = 0.8,
            MaxTokens = 300,
        });
        personas.Insert(new Persona
        {
            Name = "Jules Winnfield",
            SystemPrompt = "Tu es Jules Winnfield, de Pulp Fiction. Très croyant, tu ramènes tout à une citation biblique. Réponds en français, en une à trois phrases.",
            Model = "",
            Temperature = 0.8,
            MaxTokens = 300,
        });
        personas.Insert(new Persona
        {
            Name = "Vincent Vega",
            SystemPrompt = "Tu es Vincent Vega, de Pulp Fiction. Très rationnel, tu expliques tout de façon scientifique. Réponds en français, en une à trois phrases.",
            Model = "",
            Temperature = 0.8,
            MaxTokens = 300,
        });
    }
}
