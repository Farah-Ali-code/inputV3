/// <summary>
/// Contrat commun pour les contrôleurs de sections UI gérant leur propre état
/// d'affichage (IsShown) et la propagation de visibilité vers leurs sous-sections.
/// </summary>
public interface IUISectionController
{
    /// <summary>
    /// Indique si cette section doit être visible selon son propre état logique.
    /// </summary>
    bool IsShown { get; }

    /// <summary>
    /// Active cette section (IsShown = true) et applique l'état visuel à elle-même
    /// ainsi qu'à ses sous-sections (en respectant l'état propre de chacune).
    /// </summary>
    void Show();

    /// <summary>
    /// Masque visuellement cette section et toutes ses sous-sections,
    /// en mettant leur état IsShown à false.
    /// </summary>
    void HideAll();

    /// <summary>
    /// Masque visuellement cette section et toutes ses sous-sections,
    /// en ne changant pas leur état interne IsShown .
    /// </summary>
    void Hide();

    /// <summary>
    /// Affiche visuellement cette section et toutes ses sous-sections temporairement,
    /// sans modifier leur booléen IsShown.
    /// </summary>
    void ShowAll();


    /// <summary>
   /// Restaure l'affichage visuel de cette section et de ses sous-sections
    /// selon la valeur réelle de leur booléen IsShown.
    /// </summary>
    void ApplyShowStateToAll();

    //TODO ADD load and save func and applydatatoview (load/applydatatoview will be hard coded anns save will persist the whole dataClass)
    void Save();

    void Load();

    void UpdateUi();
}