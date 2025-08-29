using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Azure;
using Azure.AI.TextAnalytics;
using Microsoft.AspNetCore.Mvc;

namespace AzureAIWebApp.Controllers
{
    public class TextToSpeechController : Controller
    {
        private readonly IConfiguration _configuration;

        public TextToSpeechController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpGet]
        public IActionResult Index() => View();

        [HttpPost]
        public async Task<IActionResult> ConvertTextToSpeech([FromForm] List<string> texts)
        {
            if (texts == null || !texts.Any())
                return BadRequest("A lista de textos não pode estar vazia.");

            string endpoint = _configuration["AITextAnalyticsEndpoint"];
            string key = _configuration["AITextAnalyticsKey"];

            var client = new TextAnalyticsClient(new Uri(endpoint), new AzureKeyCredential(key));

            try
            {
                // 1) ativa Opinion Mining
                var options = new AnalyzeSentimentOptions
                {
                    IncludeOpinionMining = true
                };

                // 2) cria os documentos já marcando PT-BR como idioma
                var inputs = texts
                    .Select((txt, idx) => new TextDocumentInput(id: idx.ToString(), text: txt)
                    {
                        Language = "pt-BR"
                    })
                    .ToList();

                // 3) dispara a análise com options
                var response = await client.AnalyzeSentimentBatchAsync(inputs, options);

                var resultados = new List<object>();
                for (int i = 0; i < response.Value.Count; i++)
                {
                    var docSent = response.Value[i].DocumentSentiment;

                    // 4) percorre sentenças e extrai opiniões
                    var opinioes = new List<object>();
                    foreach (var sent in docSent.Sentences)
                        foreach (var op in sent.Opinions)
                            opinioes.Add(new
                            {
                                Aspecto = op.Target.Text,
                                SentimentoAspecto = op.Target.Sentiment,
                                ConfidenceScores = new
                                {
                                    op.Target.ConfidenceScores.Positive,
                                    op.Target.ConfidenceScores.Negative
                                },
                                OpinioesRelativas = op.Assessments.Select(a => new {
                                    Texto = a.Text,
                                    Sentimento = a.Sentiment,
                                    ConfidenceScores = new
                                    {
                                        a.ConfidenceScores.Positive,
                                        a.ConfidenceScores.Negative
                                    }
                                }).ToList()
                            });

                    // 5) monta o objeto de retorno
                    resultados.Add(new
                    {
                        Texto = texts[i],
                        SentimentoDocumento = docSent.Sentiment,
                        Positivo = docSent.ConfidenceScores.Positive,
                        Neutro = docSent.ConfidenceScores.Neutral,
                        Negativo = docSent.ConfidenceScores.Negative,
                        OpiniaoMining = opinioes
                    });
                }

                ViewBag.Resultados = resultados;
                return View("Index");
            }
            catch (RequestFailedException ex)
            {
                return BadRequest($"Erro ao analisar sentimento: {ex.Message}");
            }
        }

    }
}
