using System;
using System.Collections.Generic;
using System.Reflection;
using FortRise;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Monocle;
using MonoMod.Cil;
using MonoMod.Utils;
using TFModFortRiseProfiles;
using TowerFall;

namespace TFModFortRiseLoaderAI
{
  public class MyRollcallElement : IHookable
  {
    public static Dictionary<int, String> humanPlayerName = new Dictionary<int, String>(8);
    public static Dictionary<int, Image> upArrow = new Dictionary<int, Image>(8);
    public static Dictionary<int, Image> downArrow = new Dictionary<int, Image>(8);

    public static void Load(IHarmony harmony)
    {
      harmony.Patch(
          AccessTools.DeclaredConstructor(typeof(RollcallElement), [
                                                                        typeof(int),
                                                                    ]),
          postfix: new HarmonyMethod(ctor_patch)
      );

      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(RollcallElement), nameof(RollcallElement.Render)),
          prefix: new HarmonyMethod(Render_patch),
          postfix: new HarmonyMethod(Keys_postfix)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(RollcallElement), nameof(RollcallElement.Render)),
          postfix: new HarmonyMethod(AiName_postfix)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(RollcallElement), "NotJoinedUpdate"),
          prefix: new HarmonyMethod(NotJoinedUpdate_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(RollcallElement), "ForceStart"),
          prefix: new HarmonyMethod(ForceStart_patch)
      );
      harmony.Patch(
          AccessTools.DeclaredMethod(typeof(RollcallElement), "StartVersus"),
          prefix: new HarmonyMethod(StartVersus_patch)
      );
      try
      {
        harmony.Patch(
            AccessTools.DeclaredMethod(typeof(MainMenu), "CreateRollcall"),
            prefix: new HarmonyMethod(CreateRollcall_prefix)
        );
      }
      catch (Exception e)
      {
        Logger.Error($"[Rollcall] remise a zero des cases cachees non posee : {e.Message}");
      }
    }

    /// <summary>
    /// Libere les cases que l'ecran de selection ne montre pas.
    ///
    /// Apres une partie a huit (Wider de WiderSet), les IA des cases 5 a 8 restaient
    /// inscrites (TFGame.Players a vrai). De retour en Standard, ces cases n'ont plus
    /// de portrait, mais le jeu les compte toujours : l'ecran se croyait plein et
    /// refusait les quatre premiers joueurs. Il fallait repasser en Wider pour les
    /// retirer a la main.
    ///
    /// A chaque ouverture de l'ecran, donc, toute case au-dela de celles affichees est
    /// desinscrite, et une IA qui la tenait rend la place a l'humain (son entree
    /// d'origine). Les cases visibles gardent leur choix.
    /// </summary>
    public static void CreateRollcall_prefix()
    {
      try
      {
        if (TFGame.Players == null)
        {
          return;
        }

        int shown = IsWide ? 8 : 4;
        for (int i = shown; i < TFGame.Players.Length && i < 8; i++)
        {
          TFGame.Players[i] = false;

          if (TFModFortRiseLoaderAIModule.currentPlayerType.TryGetValue(i, out string type)
              && !"HUMAN".Equals(type) && !"NONE".Equals(type))
          {
            bool human = TFModFortRiseLoaderAIModule.savedHumanPlayerInput.TryGetValue(i, out PlayerInput input);
            TFModFortRiseLoaderAIModule.currentPlayerType[i] = human ? "HUMAN" : "NONE";
            if (human && TFGame.PlayerInputs != null && i < TFGame.PlayerInputs.Length)
            {
              TFGame.PlayerInputs[i] = input;
            }

            if (humanPlayerName.TryGetValue(i, out string name) && !string.IsNullOrEmpty(name))
            {
              TFModFortRiseLoaderAIModule.Instance?.ProfilesModApi?.SetPlayerName(i, name);
            }

            Logger.Info($"[Rollcall] case {i + 1} cachee : IA {type} retiree");
          }
        }
      }
      catch (Exception e)
      {
        Logger.Error($"[Rollcall] cases cachees non liberees : {e.Message}");
      }
    }

    public static void ctor_patch(RollcallElement __instance, int playerIndex)
    {
      //typeof(EigthPlayerImport).ModInterop();
      //typeof(ProfilesImport).ModInterop();
      //var ProfilesModApi = TFModFortRiseLoaderAIModule.Instance.ProfilesModApi;
      //TFModFortRiseLoaderAIModule.Instance.ProfilesModApi = TFModFortRiseLoaderAIModule.Instance.Context.Interop.GetApi<IProfilesModApi>("TFModFortRiseProfiles");
      //if (widerSetApi is null)
      //{
      //  return 0;
      //}

      //return widerSetApi.IsWide ? 55 : 0;

      var dynData = DynamicData.For(__instance);

      if (TFModFortRiseLoaderAIModule.savedHumanPlayerInput.ContainsKey(playerIndex))
      {
        TFGame.PlayerInputs[playerIndex] = TFModFortRiseLoaderAIModule.savedHumanPlayerInput[playerIndex];
        dynData.Set("input", TFGame.PlayerInputs[playerIndex]);
      }
      if (!TFModFortRiseLoaderAIModule.GetPlayerTypePlaying(playerIndex).Equals("HUMAN"))
      {
        TFModFortRiseLoaderAIModule.Instance.ProfilesModApi?.SetPlayerName(playerIndex, TFModFortRiseLoaderAIModule.GetAIPlayerName(playerIndex));
      }
      //if (TFModFortRiseLoaderAIModule.Instance.ProfilesModApi.GetPlayerName == null) {
      //  throw new Exception("ProfilesModApi.GetPlayerName is null");
      //}
      if (TFModFortRiseLoaderAIModule.GetPlayerTypePlaying(playerIndex).Equals("HUMAN"))
      {
        humanPlayerName[playerIndex] = TFModFortRiseLoaderAIModule.Instance.ProfilesModApi?.GetPlayerName(playerIndex);
      }


      Color color = Color.White;
      upArrow[playerIndex] = new Image(TFGame.Atlas["versus/playerIndicator"]);
      upArrow[playerIndex].FlipY = true;
      upArrow[playerIndex].Visible = true;
      upArrow[playerIndex].Color = color;
      __instance.Add((Component)upArrow[playerIndex]);
      upArrow[playerIndex].X = -4;
      upArrow[playerIndex].Y = 0;

      downArrow[playerIndex] = new Image(TFGame.Atlas["versus/playerIndicator"]);
      downArrow[playerIndex].Visible = true;
      __instance.Add((Component)downArrow[playerIndex]);
      downArrow[playerIndex].X = -4;
      downArrow[playerIndex].Y = 0;
      downArrow[playerIndex].Color = color;

      dynData.Dispose();
    }

    public static void SetAllPLayerInput()
    {
      for (var i = 0; i < TFGame.Players.Length; i++)
      {
        if (TFGame.Players[i])
        {
          TFGame.PlayerInputs[i] = TFModFortRiseLoaderAIModule.GetCurrentPlayerInput(i);
        }
      }
    }
    public static void ForceStart_patch(Level __instance)
    {
      SetAllPLayerInput();
    }
    public static void StartVersus_patch(Level __instance)
    {
      SetAllPLayerInput();
    }


    public static void Render_patch(Level __instance)
    {
      var dynData = DynamicData.For(__instance);
      int playerIndex = (int)dynData.Get("playerIndex");
      //SetPlayerName(playerIndex);
      // **Les fleches haut/bas s'affichent AUSSI sur une case sans humain.**
      //
      // Elles etaient conditionnees a la fleche droite du jeu, celle qui sert a changer
      // d'archer : cette fleche n'apparait qu'une fois la case rejointe par un humain,
      // si bien qu'un emplacement tenu par une IA - ou vide - n'annoncait rien. Le geste
      // marchait pourtant : NotJoinedUpdate lit deja MenuUp et MenuDown dans cet etat.
      // On ne montrait simplement pas qu'il existait.
      //
      // La seule condition qui compte est donc "y a-t-il autre chose a choisir", et
      // c'est celle qui reste.
      if (TFModFortRiseLoaderAIModule.IsThereOtherPlayerType(playerIndex))
      {
        if ("NONE".Equals(TFModFortRiseLoaderAIModule.PreviousPlayerTypeExist(playerIndex)))
        {
          upArrow[playerIndex].Visible = false;
        }
        else
        {
          upArrow[playerIndex].Visible = true;
        }

        if ("NONE".Equals(TFModFortRiseLoaderAIModule.NextPlayerTypeExist(playerIndex)))
        {
          downArrow[playerIndex].Visible = false;
        }
        else
        {
          downArrow[playerIndex].Visible = true;
        }

        var arrowSine = DynamicData.For(dynData.Get("arrowSine"));
        var rightArrowWiggle = (bool)dynData.Get("rightArrowWiggle");
        var arrowWiggle = DynamicData.For(dynData.Get("arrowWiggle"));
        float arrowSineValue = (float)arrowSine.Get("Value");
        float arrowWiggleValue = (float)arrowWiggle.Get("Value");

        int upY = -62;
        int downY = -46;
        if (TFGame.Players.Length > 4) {
          //if (EigthPlayerImport.LaunchedEightPlayer())
          //{
          //  upY = -53;
          //  downY = -37;
          //}
        } 
        upArrow[playerIndex].Y = (float)(upY + arrowSineValue * 3.0 + 5.0 * (rightArrowWiggle ? arrowWiggleValue : 0.0));
        downArrow[playerIndex].Y = (float)(downY - arrowSineValue * 3.0 + 5.0 * (!rightArrowWiggle ? arrowWiggleValue : 0.0));
        arrowSine.Dispose();
        arrowWiggle.Dispose();
      }
      else
      {
        upArrow[playerIndex].Visible = false;
        downArrow[playerIndex].Visible = false;
      }

      dynData.Dispose();

    }
    /// <summary>Ecart horizontal des deux touches de changement d'archer.</summary>
    private const float KeysOffsetX = 22f;

    /// <summary>
    /// Ecrit sur le portrait le NOM des touches qui servent ici.
    ///
    /// Les triangles disent qu'on peut monter et descendre ; ils ne disent pas avec
    /// quoi, et c'est ce qui manquait. Un emplacement tenu par une IA n'a le plus
    /// souvent pas de manette : son entree est le clavier de secours, ou le haut et le
    /// bas du joueur 1 sont A et Q. Les fleches du dessin laissaient croire aux fleches
    /// du clavier.
    ///
    /// <b>Cinq touches et pas deux, parce que trois autres se devinent encore moins.</b>
    /// Gauche et droite changent d'archer, et la tenue de rechange se joue sur la touche
    /// d'ESQUIVE - le jeu definit <c>MenuAlt</c> comme <c>Config.Dodge</c>. Sur un
    /// emplacement d'IA, cette esquive est F13 pour le joueur 1 : une touche que
    /// personne n'a sur son clavier, et que personne n'irait chercher.
    ///
    /// **Pose par-dessus, sans rien retirer.** Le dessin des triangles reste ce qu'il
    /// est ; ces lignes ne font que le completer.
    ///
    /// Seulement sur les emplacements tenus par une IA, et seulement s'il y a
    /// effectivement autre chose a choisir : ailleurs ce serait du texte sur un visage
    /// pour annoncer un geste sans effet.
    /// </summary>
    public static void Keys_postfix(RollcallElement __instance)
    {
      DynamicData dynData = null;

      try
      {
        dynData = DynamicData.For(__instance);
        int playerIndex = (int)dynData.Get("playerIndex");

        if (!TFModFortRiseLoaderAIModule.IsThereOtherPlayerType(playerIndex))
        {
          return;
        }

        if (!TFModFortRiseLoaderAIModule.currentPlayerType.TryGetValue(playerIndex, out string type)
            || "HUMAN".Equals(type) || "NONE".Equals(type))
        {
          return;
        }

        var input = dynData.Get("input") as PlayerInput;
        if (input == null)
        {
          return;
        }

        Vector2 at = __instance.Position;

        // Taille PLEINE, jamais reduite : la police du jeu est faite de pixels dessines
        // un par un, et la reduire n'en rapetisse pas les lettres, elle en efface des
        // traits. A 0,6 il ne restait que des points blancs.
        Line(ControlNames.Of(input, ControlNames.Action.Up), "^ ", at, 0f, -18f);
        Line(ControlNames.Of(input, ControlNames.Action.Down), "v ", at, 0f, 6f);

        Line(ControlNames.Of(input, ControlNames.Action.Left), "<", at, -KeysOffsetX, -6f);
        Line(ControlNames.Of(input, ControlNames.Action.Right), ">", at, KeysOffsetX, -6f);

        Line(ControlNames.Of(input, ControlNames.Action.Alt), "ALT ", at, 0f, 18f);
      }
      catch (Exception e)
      {
        // L'ecran de selection doit rester utilisable : sans lui on ne lance plus rien.
        Logger.Error($"[Rollcall] nom des touches non affiche : {e.Message}");
      }
      finally
      {
        dynData?.Dispose();
      }
    }

    /// <summary>Hauteur du nom de l'IA, entre les deux triangles : la ou Archer pose le sien.</summary>
    private const float AiNameY = -52f;

    /// <summary>
    /// Place du nom en mode huit joueurs (Wider de WiderSet) : en haut du portrait, a
    /// droite de l'icone de manette et sous le libelle "P2".
    ///
    /// La hauteur des quatre joueurs ne convient pas ici : les portraits sont deux fois
    /// plus petits et sur deux rangees, le nom tombait sur le titre FIGHT! pour la
    /// rangee du haut et entre les deux rangees pour celle du bas.
    /// </summary>
    private const float WideAiNameX = 14f;
    private const float WideAiNameY = -26f;

    private static bool wideLooked;
    private static PropertyInfo wideProperty;

    /// <summary>
    /// Le mode Wider de WiderSet, lu par reflexion : pas de dependance au mod.
    ///
    /// Pas TFGame.Players.Length : WiderSet agrandit les tableaux a huit des qu'il est
    /// installe, ecran Standard compris.
    /// </summary>
    private static bool IsWide
    {
      get
      {
        if (!wideLooked)
        {
          wideLooked = true;
          try
          {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
              Type t = asm.GetType("Teuria.WiderSet.WiderSetModule", false);
              if (t != null)
              {
                wideProperty = t.GetProperty("IsWide", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                break;
              }
            }
          }
          catch (Exception e)
          {
            Logger.Info($"[Rollcall] WiderSet illisible : {e.Message}");
          }
        }

        try
        {
          return wideProperty != null && (bool)wideProperty.GetValue(null);
        }
        catch
        {
          return false;
        }
      }
    }

    /// <summary>
    /// Ecrit sur le portrait le nom de l'IA qui tient l'emplacement.
    ///
    /// Sans le mod Archer, rien d'autre ne le dit : la case garde le nom par defaut du
    /// jeu, et faire defiler les IA avec haut et bas ne changeait rien a l'ecran.
    ///
    /// **Seulement quand Archer est absent.** Archer ecrit deja "KEPLER 2" a cet
    /// endroit ; le dessiner aussi doublerait le nom.
    ///
    /// Le type seul, sans le numero du joueur : le numero est deja sur le portrait, et
    /// un nom court tient dans les portraits etroits du mode huit joueurs.
    /// </summary>
    public static void AiName_postfix(RollcallElement __instance)
    {
      DynamicData dynData = null;

      try
      {
        if (TFModFortRiseLoaderAIModule.Instance?.ProfilesModApi != null)
        {
          return;
        }

        dynData = DynamicData.For(__instance);
        int playerIndex = (int)dynData.Get("playerIndex");

        if (!TFModFortRiseLoaderAIModule.currentPlayerType.TryGetValue(playerIndex, out string type)
            || "HUMAN".Equals(type) || "NONE".Equals(type))
        {
          return;
        }

        if (IsWide)
        {
          Line(type, "", __instance.Position, WideAiNameX, WideAiNameY);
        }
        else
        {
          Line(type, "", __instance.Position, 0f, AiNameY);
        }
      }
      catch (Exception e)
      {
        Logger.Error($"[Rollcall] nom de l'IA non affiche : {e.Message}");
      }
      finally
      {
        dynData?.Dispose();
      }
    }

    /// <summary>
    /// Une ligne, prefixee du signe qui dit a quoi elle sert.
    ///
    /// Le libelle ENTIER passe par le filtre de police, et non le seul nom de touche :
    /// le signe ajoute devant n'est pas garanti dessinable, et un caractere inconnu fait
    /// lever MeasureString en plein rendu - donc tomber le jeu.
    /// </summary>
    private static void Line(string key, string sign, Vector2 at, float dx, float dy)
    {
      if (string.IsNullOrEmpty(key))
      {
        return;
      }

      Draw.OutlineTextCentered(TFGame.Font, ControlNames.Safe(sign + key),
          at + new Vector2(dx, dy), Color.White, Color.Black, 1f);
    }

    public static void NotJoinedUpdate_patch(Level __instance)
    {
      var dynData = DynamicData.For(__instance);
      int playerIndex = (int)dynData.Get("playerIndex");
      if (dynData.Get("input") == null)
        return;
      var input = DynamicData.For(dynData.Get("input"));
      if (input == null)
        return;

      var ProfilesModApi = TFModFortRiseLoaderAIModule.Instance.ProfilesModApi;

      var MenuUp = (bool)input.Get("MenuUp");
      var MenuDown = (bool)input.Get("MenuDown");

      if (TFModFortRiseLoaderAIModule.IsThereOtherPlayerType(playerIndex))
      { //at leat 2 player type
        // Move up 


        String previousPlayerType = TFModFortRiseLoaderAIModule.PreviousPlayerTypeExist(playerIndex);
        String nextPlayerType = TFModFortRiseLoaderAIModule.NextPlayerTypeExist(playerIndex);

        if (MenuUp
            && !"NONE".Equals(previousPlayerType))
        {
          if (TFModFortRiseLoaderAIModule.currentPlayerType[playerIndex].Equals("HUMAN"))
          {
            humanPlayerName[playerIndex] = ProfilesModApi?.GetPlayerName(playerIndex);
          }

          TFModFortRiseLoaderAIModule.currentPlayerType[playerIndex] = previousPlayerType;

          if (!previousPlayerType.Equals("HUMAN"))
          {
            ProfilesModApi?.SetPlayerName(playerIndex, TFModFortRiseLoaderAIModule.GetAIPlayerName(playerIndex));
          }
          if (previousPlayerType.Equals("HUMAN"))
          {
            ProfilesModApi?.SetPlayerName(playerIndex, humanPlayerName[playerIndex]);
          }
        }

        // Move down
        if (MenuDown
            && !"NONE".Equals(nextPlayerType))
        {
          if (TFModFortRiseLoaderAIModule.currentPlayerType[playerIndex].Equals("HUMAN"))
          {
            humanPlayerName[playerIndex] = ProfilesModApi?.GetPlayerName(playerIndex);
          }

          TFModFortRiseLoaderAIModule.currentPlayerType[playerIndex] = nextPlayerType;

          if (!nextPlayerType.Equals("HUMAN"))
          {
            ProfilesModApi?.SetPlayerName(playerIndex, TFModFortRiseLoaderAIModule.GetAIPlayerName(playerIndex));
          }
          if (nextPlayerType.Equals("HUMAN"))
          {
            ProfilesModApi?.SetPlayerName(playerIndex, humanPlayerName[playerIndex]);
          }
        }
      }
      dynData.Dispose();
    }
  }
}
