using System;
using System.Collections.Generic;

namespace SopalTrace.Domain.Entities;

/// <summary>Employé de Sopal, fourni par l'ERP et seulement lu par l'application.</summary>
public partial class Employe
{
    public int Id { get; set; }

    public string Matricule { get; set; } = null!;

    public string Nom { get; set; } = null!;

    /// <summary>Compte du domaine : « SOPAL\prenom.nom ». NULL = pas de compte Windows, connexion par formulaire.</summary>
    public string? CompteWindows { get; set; }

    public string? Email { get; set; }

    /// <summary>Rôle dans Sopal, donné par l'ERP : information seulement. Le rôle dans SopalTrace est UtilisateursApp.Role.</summary>
    public string? RoleMetier { get; set; }

    public bool Actif { get; set; }

    public virtual ICollection<DocumentEntete> DocumentEnteteCreeParNavigations { get; set; } = new List<DocumentEntete>();

    public virtual ICollection<DocumentEntete> DocumentEnteteModifieParNavigations { get; set; } = new List<DocumentEntete>();

    public virtual ICollection<ExecControleDocumentStatut> ExecControleDocumentStatuts { get; set; } = new List<ExecControleDocumentStatut>();

    public virtual ICollection<ExecControleLigneReponse> ExecControleLigneReponses { get; set; } = new List<ExecControleLigneReponse>();

    public virtual ICollection<ExecControleTranche> ExecControleTranches { get; set; } = new List<ExecControleTranche>();

    public virtual ICollection<ExecPieceType> ExecPieceTypes { get; set; } = new List<ExecPieceType>();

    public virtual ICollection<ExecRcPosteBilan> ExecRcPosteBilans { get; set; } = new List<ExecRcPosteBilan>();

    public virtual ICollection<ExecRcPosteReponse> ExecRcPosteReponses { get; set; } = new List<ExecRcPosteReponse>();

    public virtual ICollection<ExecRegistreTracabilite> ExecRegistreTracabiliteCancelledByNavigations { get; set; } = new List<ExecRegistreTracabilite>();

    public virtual ICollection<ExecRegistreTracabilite> ExecRegistreTracabiliteMatriculeOperateurNavigations { get; set; } = new List<ExecRegistreTracabilite>();

    public virtual ICollection<ExecSessionPost> ExecSessionPostEndedByNavigations { get; set; } = new List<ExecSessionPost>();

    public virtual ICollection<ExecSessionPost> ExecSessionPostStartedByNavigations { get; set; } = new List<ExecSessionPost>();

    public virtual ICollection<ExecVerifMachineReponse> ExecVerifMachineReponses { get; set; } = new List<ExecVerifMachineReponse>();

    public virtual ICollection<FormCodeChange> FormCodeChanges { get; set; } = new List<FormCodeChange>();

    public virtual ICollection<GeneratedDocument> GeneratedDocuments { get; set; } = new List<GeneratedDocument>();

    public virtual ICollection<MagExpeditionBl> MagExpeditionBls { get; set; } = new List<MagExpeditionBl>();

    public virtual ICollection<MagPreparationOf> MagPreparationOfs { get; set; } = new List<MagPreparationOf>();

    public virtual PreassignedRole? PreassignedRole { get; set; }

    public virtual ICollection<RefFormulaire> RefFormulaireCreeParNavigations { get; set; } = new List<RefFormulaire>();

    public virtual ICollection<RefFormulaire> RefFormulaireModifieParNavigations { get; set; } = new List<RefFormulaire>();

    public virtual ICollection<ReportTemplateAssignment> ReportTemplateAssignments { get; set; } = new List<ReportTemplateAssignment>();

    public virtual ICollection<ReportTemplateVersion> ReportTemplateVersionPublishedByNavigations { get; set; } = new List<ReportTemplateVersion>();

    public virtual ICollection<ReportTemplateVersion> ReportTemplateVersionUploadedByNavigations { get; set; } = new List<ReportTemplateVersion>();

    public virtual UtilisateursApp? UtilisateursApp { get; set; }
}
