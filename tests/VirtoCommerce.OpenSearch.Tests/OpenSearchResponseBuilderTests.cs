using System;
using System.Collections.Generic;
using System.Text;
using FluentAssertions;
using OpenSearch.Client;
using OpenSearch.Net;
using VirtoCommerce.OpenSearch.Data;
using VirtoCommerce.SearchModule.Core.Model;
using Xunit;
using OpenSearchRequest = OpenSearch.Client.SearchRequest;
using SearchRequest = VirtoCommerce.SearchModule.Core.Model.SearchRequest;

namespace VirtoCommerce.OpenSearch.Tests;

[Trait("Category", "Unit")]
public class OpenSearchResponseBuilderTests
{
    [Fact]
    public void ToSearchResponse_NoDocumentsFound_ShouldReturnAggregations()
    {
        // Arrange
        const string body = """
            {
                "took": 1,
                "timed_out": false,
                "_shards": { "total": 1, "successful": 1, "skipped": 0, "failed": 0 },
                "hits": { "total": { "value": 0, "relation": "eq" }, "max_score": null, "hits": [] },
                "aggregations": {
                    "sterms#color": {
                        "doc_count_error_upper_bound": 0,
                        "sum_other_doc_count": 0,
                        "buckets": [{ "key": "Red", "doc_count": 2 }]
                    }
                }
            }
            """;
        var connection = new InMemoryConnection(Encoding.UTF8.GetBytes(body));
        var client = new OpenSearchClient(new ConnectionSettings(new SingleNodeConnectionPool(new Uri("http://localhost:9200")), connection));
        var request = new SearchRequest
        {
            Aggregations = new List<AggregationRequest> { new TermAggregationRequest { FieldName = "color" } }
        };

        // Act
        var response = client.Search<SearchDocument>(new OpenSearchRequest("index"));
        var result = response.ToSearchResponse(request);

        // Assert
        result.TotalCount.Should().Be(0);
        var value = result.Aggregations.Should().ContainSingle().Which.Values.Should().ContainSingle().Which;
        value.Id.Should().Be("Red");
        value.Count.Should().Be(2);
    }
}
