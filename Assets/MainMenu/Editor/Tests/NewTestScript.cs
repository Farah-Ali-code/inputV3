using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using uxmlBidingsGeneratorNs;

    //TODO the merged have changes update ts 
    public class MergeDevHandlersAndGeneratedCodeTests{
        private object _targetGeneratorInstance;
        private MethodInfo _mergeMethod;

        [SetUp]
        public void SetUp()
        {
            // Arrange commun : remplace "YourGeneratorClass" par le nom réel de ta classe Editor
            _targetGeneratorInstance = new UxmlBindingGenerator();
            _mergeMethod = typeof(UxmlBindingGenerator).GetMethod(
                "MergeDevHandlersAndGeneratedCode",
                BindingFlags.NonPublic | BindingFlags.Instance
            );
            Assert.IsNotNull(_mergeMethod, "La méthode privée MergeDevHandlersAndGeneratedCode est introuvable.");
        }

        private string InvokeMerge(
            string existingDevBlock,
            IEnumerable<(string ElementName, string unityType, string CSharpValueType)> currentInputElements)
        {
            return (string)_mergeMethod.Invoke(
                _targetGeneratorInstance,
                new object[] { existingDevBlock, currentInputElements }
            );
        }

        // Cas 1 : nomMethode V + inputField X -> la méthode existe déjà mais l'input est absent -> ajout de // [DEPRECATED]
        [Test]
        public void Cas1_MethodePresente_InputAbsent_AjouteCommentaireDeprecated()
        {
            // Cas 1 (nomMethode V + inputField X) : OnHealthChanged est déjà présent dans le bloc dev,
            // mais "Health" ne figure plus dans currentInputElements. La méthode doit être marquée // [DEPRECATED].
            // Arrange
            string existingDevBlock =
                "    private void OnHealthChanged(float value)\n" +
                "    {\n" +
                "        // Code personnalisé du dev à conserver\n" +
                "    }";
            var currentInputs = Array.Empty<(string ElementName, string unityType, string CSharpValueType)>();

            // Act
            string result = InvokeMerge(existingDevBlock, currentInputs);

            // Assert
            StringAssert.Contains("// [DEPRECATED] Input absent du UXML", result);
            StringAssert.Contains("private void OnHealthChanged(float value)", result);
            StringAssert.Contains("// Code personnalisé du dev à conserver", result);
        }



        // Cas 3 : nomMethode X + inputField V -> méthode absente mais input présent -> crée la fonction vide
        [Test]
        public void Cas3_MethodeAbsente_InputPresent_CreeNouvelleFonction()
        {
            // Cas 3 (nomMethode X + inputField V) : "Volume" est présent dans currentInputElements,
            // mais OnVolumeChanged est absent du bloc existant. La méthode doit être générée.
            // Arrange
            string existingDevBlock = string.Empty;
            var currentInputs = new List<(string ElementName, string unityType, string CSharpValueType)>
            {
                ("Volume", "Slider", "float")
            };

            // Act
            string result = InvokeMerge(existingDevBlock, currentInputs);

            // Assert
            StringAssert.Contains("public void OnVolumeChanged(float value)", result);
            StringAssert.Contains("{\n    }", result.Replace("\r\n", "\n"));
        }

        // Cas 4 : nomMethode V + inputField V -> méthode présente et input présent -> conserve l'existant sans dupliquer
        [Test]
        public void Cas4_MethodePresente_InputPresent_ConserveCodeDevSansDupliquer()
        {
            // Cas 4 (nomMethode V + inputField V) : OnScoreChanged existe déjà et "Score" est toujours présent
            // dans currentInputElements. Le code écrit par le dev doit être préservé sans doublon.
            // Arrange
            string existingDevBlock =
                "    private void OnScoreChanged(int value)\n" +
                "    {\n" +
                "        UpdateScoreHud(value);\n" +
                "    }";
            var currentInputs = new List<(string ElementName, string unityType, string CSharpValueType)>
            {
                ("Score", "IntegerField", "int")
            };

            // Act
            string result = InvokeMerge(existingDevBlock, currentInputs);

            // Assert
            StringAssert.Contains("UpdateScoreHud(value);", result);
            StringAssert.DoesNotContain("// [DEPRECATED]", result);

            // Vérifie qu'une seule occurrence de "OnScoreChanged" apparaît dans le résultat
            int firstIndex = result.IndexOf("OnScoreChanged", StringComparison.Ordinal);
            int lastIndex = result.LastIndexOf("OnScoreChanged", StringComparison.Ordinal);
            Assert.GreaterOrEqual(firstIndex, 0);
            Assert.AreEqual(firstIndex, lastIndex, "La méthode OnScoreChanged ne doit pas être dupliquée.");
        }
    }



