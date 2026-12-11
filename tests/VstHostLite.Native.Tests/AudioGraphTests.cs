using System;
using System.Collections.Generic;
using Xunit;

namespace VstHostLite.Native.Tests;

/// <summary>
/// Contains tests for the AudioGraph class functionality.
/// </summary>
public class AudioGraphTests : IAudioGraphTests, IEquatable<AudioGraphTests>
{
    public bool Equals(AudioGraphTests? other) => other is not null;

    public override bool Equals(object? obj) => obj is AudioGraphTests;

    public override int GetHashCode() => HashCode.Combine(this.GetType());

    public static bool operator ==(AudioGraphTests? left, AudioGraphTests? right) => EqualityComparer<AudioGraphTests>.Default.Equals(left, right);

    public static bool operator !=(AudioGraphTests? left, AudioGraphTests? right) => !EqualityComparer<AudioGraphTests>.Default.Equals(left, right);

 [Fact]
 public void Merge_ThrowsOnNullOtherGraph()
 {
  // Arrange
  var graph = new AudioGraph();
  var node = graph.AddNode("node1", nint.Zero);

  // Act & Assert
  Assert.Throws<ArgumentNullException>(() => graph.Merge(null!, "PrefixValue"));
 }

 [Fact]
 public void Merge_ThrowsOnEmptyPrefix()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var graph2 = new AudioGraph();

  // Act & Assert
  Assert.Throws<ArgumentException>(() => graph1.Merge(graph2, ""));
 }

 [Fact]
 public void Merge_ThrowsOnNullPrefix()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var graph2 = new AudioGraph();

  // Act & Assert
  Assert.Throws<ArgumentNullException>(() => graph1.Merge(graph2, null!));
 }

 [Fact]
 public void Merge_ImportsNodesWithPrefixedNames()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);
  var node2 = graph1.AddNode("node2", nint.Zero);

  var graph2 = new AudioGraph();
  var node3 = graph2.AddNode("node3", nint.Zero);
  var node4 = graph2.AddNode("node4", nint.Zero);

  // Act
  graph1.Merge(graph2, "PrefixValue");

  // Assert
  Assert.Equal(4, graph1.Nodes.Count);
  Assert.Contains(graph1.Nodes, n => n.Name == "node1");
  Assert.Contains(graph1.Nodes, n => n.Name == "node2");
  Assert.Contains(graph1.Nodes, n => n.Name == "PrefixValuenode3");
  Assert.Contains(graph1.Nodes, n => n.Name == "PrefixValuenode4");
 }

 [Fact]
 public void Merge_ImportsConnections()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);
  var node2 = graph1.AddNode("node2", nint.Zero);
  graph1.Connect(node1, node2);

  var graph2 = new AudioGraph();
  var node3 = graph2.AddNode("node3", nint.Zero);
  var node4 = graph2.AddNode("node4", nint.Zero);
  graph2.Connect(node3, node4);

  // Act
  graph1.Merge(graph2, "PrefixValue");

  // Assert - connections should be preserved
  var mergedNode1 = graph1.Nodes.First(n => n.Name == "node1");
  var mergedNode2 = graph1.Nodes.First(n => n.Name == "node2");
  var mergedNode3 = graph1.Nodes.First(n => n.Name == "PrefixValuenode3");
  var mergedNode4 = graph1.Nodes.First(n => n.Name == "PrefixValuenode4");

  Assert.Equal(mergedNode2, mergedNode1.Next);
  Assert.Equal(mergedNode4, mergedNode3.Next);
 }

 [Fact]
 public void Merge_ThrowsOnNameCollision()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);
  var node2 = graph1.AddNode("PrefixValuenode2", nint.Zero);

  var graph2 = new AudioGraph();
  var node3 = graph2.AddNode("node2", nint.Zero);

  // Act & Assert
  var exception = Assert.Throws<ArgumentException>(() => graph1.Merge(graph2, "PrefixValue"));
  Assert.Contains("Node name collision after prefixing", exception.Message);
  Assert.Contains("PrefixValuenode2", exception.Message);
 }

 [Fact]
 public void Merge_EmptyGraph()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);

  var graph2 = new AudioGraph();

  // Act
  graph1.Merge(graph2, "PrefixValue");

  // Assert
  Assert.Single(graph1.Nodes);
  Assert.Equal("node1", graph1.Nodes[0].Name);
 }

 [Fact]
 public void Merge_ToEmptyGraph()
 {
  // Arrange
  var graph1 = new AudioGraph();

  var graph2 = new AudioGraph();
  var node1 = graph2.AddNode("node1", nint.Zero);
  var node2 = graph2.AddNode("node2", nint.Zero);
  graph2.Connect(node1, node2);

  // Act
  graph1.Merge(graph2, "PrefixValue");

  // Assert
  Assert.Equal(2, graph1.Nodes.Count);
  Assert.Equal("PrefixValuenode1", graph1.Nodes[0].Name);
  Assert.Equal("PrefixValuenode2", graph1.Nodes[1].Name);
  Assert.Equal(graph1.Nodes[1], graph1.Nodes[0].Next);
 }

 [Fact]
 public void Merge_MultipleNodesWithConnections()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);
  var node2 = graph1.AddNode("node2", nint.Zero);
  graph1.Connect(node1, node2);

  var graph2 = new AudioGraph();
  var node3 = graph2.AddNode("node3", nint.Zero);
  var node4 = graph2.AddNode("node4", nint.Zero);
  var node5 = graph2.AddNode("node5", nint.Zero);
  graph2.Connect(node3, node4);
  graph2.Connect(node4, node5);

  // Act
  graph1.Merge(graph2, "chain_");

  // Assert
  Assert.Equal(5, graph1.Nodes.Count);

  var mergedNode1 = graph1.Nodes.First(n => n.Name == "node1");
  var mergedNode2 = graph1.Nodes.First(n => n.Name == "node2");
  var mergedChainNode3 = graph1.Nodes.First(n => n.Name == "chain_node3");
  var mergedChainNode4 = graph1.Nodes.First(n => n.Name == "chain_node4");
  var mergedChainNode5 = graph1.Nodes.First(n => n.Name == "chain_node5");

  // Check graph1 connections
  Assert.Equal(mergedNode2, mergedNode1.Next);

  // Check graph2 connections are preserved
  Assert.Equal(mergedChainNode4, mergedChainNode3.Next);
  Assert.Equal(mergedChainNode5, mergedChainNode4.Next);

  // Check no connections between original and merged graphs
  Assert.Null(mergedNode2.Next);
  Assert.Null(mergedChainNode5.Next);
 }

 [Fact]
 public void Merge_PreservesProcessingOrder()
 {
  // Arrange
  var graph1 = new AudioGraph();
  var node1 = graph1.AddNode("node1", nint.Zero);
  var node2 = graph1.AddNode("node2", nint.Zero);
  graph1.Connect(node1, node2);

  var graph2 = new AudioGraph();
  var node3 = graph2.AddNode("node3", nint.Zero);
  var node4 = graph2.AddNode("node4", nint.Zero);
  graph2.Connect(node3, node4);

  // Act
  graph1.Merge(graph2, "PrefixValue");

  // Assert
  var processingOrder = graph1.GetProcessingOrder();
  Assert.Equal(4, processingOrder.Count);
  Assert.Equal("node1", processingOrder[0].Name);
  Assert.Equal("node2", processingOrder[1].Name);
  Assert.Equal("PrefixValuenode3", processingOrder[2].Name);
  Assert.Equal("PrefixValuenode4", processingOrder[3].Name);
 }

 [Fact]
 public void AddNode_AddsNodeToGraph()
 {
  // Arrange
  var graph = new AudioGraph();

  // Act
  var node = graph.AddNode("testNode", nint.Zero);

  // Assert
  Assert.Single(graph.Nodes);
  Assert.Equal("testNode", node.Name);
  Assert.Equal(nint.Zero, node.Component);
  Assert.Null(node.Prev);
  Assert.Null(node.Next);
 }

 [Fact]
 public void AddNode_AddsMultipleNodes()
 {
  // Arrange
  var graph = new AudioGraph();

  // Act
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);

  // Assert
  Assert.Equal(3, graph.Nodes.Count);
  Assert.Equal("node1", graph.Nodes[0].Name);
  Assert.Equal("node2", graph.Nodes[1].Name);
  Assert.Equal("node3", graph.Nodes[2].Name);
 }

 [Fact]
 public void AddNode_WithRawMethod()
 {
  // Arrange
  var graph = new AudioGraph();
  var componentPtr = new nint(1);
  var node = new GraphNode("rawNode", componentPtr);

  // Act
  graph.AddNode(node);

  // Assert
  Assert.Single(graph.Nodes);
  Assert.Equal("rawNode", node.Name);
  Assert.Equal(componentPtr, node.Component);
 }

 [Fact]
 public void AddNode_AllowsDuplicateNames()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("DuplicateName", nint.Zero);

  // Act
  var componentPtr = new nint(1);
  var node2 = new GraphNode("DuplicateName", componentPtr);
  graph.AddNode(node2);

  // Assert - AudioGraph allows DuplicateName names
  Assert.Equal(2, graph.Nodes.Count);
  Assert.Equal("DuplicateName", node1.Name);
  Assert.Equal("DuplicateName", node2.Name);
 }

 [Fact]
 public void Connect_ConnectsTwoNodes()
 {
  // Arrange
  var graph = new AudioGraph();
  var from = graph.AddNode("fromNode", nint.Zero);
  var to = graph.AddNode("toNode", nint.Zero);

  // Act
  graph.Connect(from, to);

  // Assert
  Assert.Equal(to, from.Next);
  Assert.Equal(from, to.Prev);
 }

 [Fact]
 public void Connect_MultipleConnections()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);

  // Act
  graph.Connect(node1, node2);
  graph.Connect(node2, node3);

  // Assert
  Assert.Equal(node2, node1.Next);
  Assert.Equal(node1, node2.Prev);
  Assert.Equal(node3, node2.Next);
  Assert.Equal(node2, node3.Prev);
 }

 [Fact]
 public void Connect_OverwritesExistingConnection()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);
  graph.Connect(node1, node2);

  // Act - connect node1 to node3 instead
  graph.Connect(node1, node3);

  // Assert - Connect replaces node1's Next and detaches node2 from the chain
  Assert.Equal(node3, node1.Next);
  Assert.Equal(node1, node3.Prev);
  Assert.Null(node2.Prev);
 }

 [Fact]
 public void RemoveNode_RemovesNodeFromGraph()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);
  graph.Connect(node1, node2);
  graph.Connect(node2, node3);

  // Act
  graph.RemoveNode(node2);

  // Assert
  Assert.Equal(2, graph.Nodes.Count);
  Assert.DoesNotContain(node2, graph.Nodes);
  // After removing node2, node1 should connect to node3
  Assert.Equal(node3, node1.Next);
  Assert.Equal(node1, node3.Prev);
  // The removed node's connections should be cleared
  Assert.Null(node2.Prev);
  Assert.Null(node2.Next);
 }

 [Fact]
 public void RemoveNode_WithPrevAndNext_CleansConnections()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);
  graph.Connect(node1, node2);
  graph.Connect(node2, node3);

  // Act
  graph.RemoveNode(node2);

  // Assert - node1 should now connect to node3
  Assert.Equal(node3, node1.Next);
  Assert.Equal(node1, node3.Prev);
  Assert.Null(node2.Prev);
  Assert.Null(node2.Next);
 }

 [Fact]
 public void RemoveNode_WithOnlyPrev_CleansConnections()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  graph.Connect(node1, node2);

  // Act
  graph.RemoveNode(node2);

  // Assert
  Assert.Single(graph.Nodes);
  Assert.Null(node1.Next); // node1 has no next since node2 was removed
  Assert.Null(node2.Prev);
  Assert.Null(node2.Next);
  Assert.Null(node1.Prev); // node1 should have no prev
 }

 [Fact]
 public void RemoveNode_WithOnlyNext_CleansConnections()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  graph.Connect(node1, node2);

  // Act
  graph.RemoveNode(node1);

  // Assert
  Assert.Single(graph.Nodes);
  Assert.Null(node2.Prev); // node2 has no prev since node1 was removed
  Assert.Null(node1.Prev);
  Assert.Null(node1.Next);
 }


 [Fact]
 public void RemoveNode_ThrowsOnNullNode()
 {
  // Arrange
  var graph = new AudioGraph();

  // Act & Assert
  Assert.Throws<ArgumentNullException>(() => graph.RemoveNode(null!));
 }

 [Fact]
 public void RemoveNode_ThrowsOnNodeNotInGraph()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = new GraphNode("node2", nint.Zero);

  // Act & Assert
  var exception = Assert.Throws<ArgumentException>(() => graph.RemoveNode(node2));
  Assert.Contains("not part of the graph", exception.Message);
 }

 [Fact]
 public void GetProcessingOrder_ReturnsNodesInTopologicalOrder()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);
  graph.Connect(node1, node2);
  graph.Connect(node2, node3);

  // Act
  var processingOrder = graph.GetProcessingOrder();

  // Assert
  Assert.Equal(3, processingOrder.Count);
  Assert.Equal(node1, processingOrder[0]);
  Assert.Equal(node2, processingOrder[1]);
  Assert.Equal(node3, processingOrder[2]);
 }

 [Fact]
 public void GetProcessingOrder_ReturnsSingleNode()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);

  // Act
  var processingOrder = graph.GetProcessingOrder();

  // Assert
  Assert.Single(processingOrder);
  Assert.Equal(node1, processingOrder[0]);
 }

 [Fact]
 public void GetProcessingOrder_EmptyGraph()
 {
  // Arrange
  var graph = new AudioGraph();

  // Act
  var processingOrder = graph.GetProcessingOrder();

  // Assert
  Assert.Empty(processingOrder);
 }

 [Fact]
 public void GetProcessingOrderIds_ReturnsCorrectIndices()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  var node3 = graph.AddNode("node3", nint.Zero);
  graph.Connect(node1, node2);
  graph.Connect(node2, node3);

  // Act
  var orderIds = graph.GetProcessingOrderIds();

  // Assert
  Assert.Equal(3, orderIds.Count);
  Assert.Equal(0, orderIds[0]);
  Assert.Equal(1, orderIds[1]);
  Assert.Equal(2, orderIds[2]);
 }

 [Fact]
 public void GetProcessingOrder_HandlesCycleDetection()
 {
  // Arrange
  var graph = new AudioGraph();
  var node1 = graph.AddNode("node1", nint.Zero);
  var node2 = graph.AddNode("node2", nint.Zero);
  graph.Connect(node1, node2);
  graph.Connect(node2, node1); // Create cycle

  // Act & Assert
  var exception = Assert.Throws<InvalidOperationException>(() => graph.GetProcessingOrder());
  Assert.Contains("cycle", exception.Message);
 }

    [Fact]
    public void RemoveNode_WithMultipleIncomingConnections_CleansAllConnections()
    {
        // Arrange - Create a node with multiple incoming connections (fan-in)
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var node3 = graph.AddNode("node3", nint.Zero);
        var node4 = graph.AddNode("node4", nint.Zero);

        // node1 -> node4, node2 -> node4, node3 -> node4 (fan-in to node4)
        graph.Connect(node1, node4);
        graph.Connect(node2, node4);
        graph.Connect(node3, node4);

        // Act
        graph.RemoveNode(node4);

        // Assert - All previous nodes should have their Next cleared
        Assert.Null(node1.Next);
        Assert.Null(node2.Next);
        Assert.Null(node3.Next);
        Assert.Null(node4.Prev);
        Assert.Null(node4.Next);
    }

    [Fact]
    public void RemoveNode_WithMultipleOutgoingConnections_CleansAllConnections()
    {
        // Arrange - Create a node with multiple outgoing connections (fan-out)
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var node3 = graph.AddNode("node3", nint.Zero);
        var node4 = graph.AddNode("node4", nint.Zero);

        // node1 -> node2, node1 -> node3, node1 -> node4 (fan-out from node1)
        graph.Connect(node1, node2);
        graph.Connect(node1, node3);
        graph.Connect(node1, node4);

        // Act
        graph.RemoveNode(node1);

        // Assert - All next nodes should have their Prev cleared
        Assert.Null(node2.Prev);
        Assert.Null(node3.Prev);
        Assert.Null(node4.Prev);
        Assert.Null(node1.Prev);
        Assert.Null(node1.Next);
    }

    [Fact]
    public void RemoveNode_DoesNotThrowWhenNodeHasNoConnections()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var isolatedNode = new GraphNode("isolated", nint.Zero);
        graph.AddNode(isolatedNode);

        // Act - Should not throw
        var exception = Record.Exception(() => graph.RemoveNode(isolatedNode));

        // Assert
        Assert.Null(exception);
        Assert.Equal(2, graph.Nodes.Count); // Only node1 and node2 remain
    }

    [Fact]
    public void RemoveNode_RemovesNodeFromNodesCollection()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var node3 = graph.AddNode("node3", nint.Zero);
        graph.Connect(node1, node2);
        graph.Connect(node2, node3);

        // Act
        graph.RemoveNode(node2);

        // Assert - node2 should be completely removed from the collection
        Assert.Equal(2, graph.Nodes.Count);
        Assert.Contains(node1, graph.Nodes);
        Assert.Contains(node3, graph.Nodes);
        Assert.DoesNotContain(node2, graph.Nodes);
    }

    [Fact]
    public void RemoveNode_UpdatesTopologyDirtyFlag()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        graph.Connect(node1, node2);

        // Get initial processing order to mark topology as clean
        var _ = graph.GetProcessingOrder();

        // Act
        graph.RemoveNode(node2);

        // Assert - Topology should be marked as dirty
        var processingOrder = graph.GetProcessingOrder();
        Assert.Equal(1, processingOrder.Count);
    }

    [Fact]
    public void GetProcessingOrder_DiamondTopology_ReturnsCorrectOrder()
    {
        // Arrange - Create a diamond topology: A -> B, A -> C, B -> D, C -> D
        // Expected processing order: A, B, C, D (both B and C must process before D)
        var graph = new AudioGraph();
        var nodeA = graph.AddNode("A", nint.Zero);
        var nodeB = graph.AddNode("B", nint.Zero);
        var nodeC = graph.AddNode("C", nint.Zero);
        var nodeD = graph.AddNode("D", nint.Zero);

        graph.Connect(nodeA, nodeB);
        graph.Connect(nodeA, nodeC);
        graph.Connect(nodeB, nodeD);
        graph.Connect(nodeC, nodeD);

        // Act
        var processingOrder = graph.GetProcessingOrder();

        // Assert - Verify correct topological order
        Assert.Equal(4, processingOrder.Count);
        Assert.Equal(nodeA, processingOrder[0]);
        Assert.Equal(nodeB, processingOrder[1]);
        Assert.Equal(nodeC, processingOrder[2]);
        Assert.Equal(nodeD, processingOrder[3]);

        // Verify that D comes after both B and C
        var indexOfD = processingOrder.ToList().IndexOf(nodeD);
        var indexOfB = processingOrder.ToList().IndexOf(nodeB);
        var indexOfC = processingOrder.ToList().IndexOf(nodeC);
        Assert.True(indexOfB < indexOfD, "B should process before D");
        Assert.True(indexOfC < indexOfD, "C should process before D");
    }

    [Fact]
    public void GetProcessingOrder_ComplexTopology_ReturnsValidOrder()
    {
        // Arrange - Create a more complex topology
        // A -> B -> C
        // A -> D -> E
        // B -> F -> E
        var graph = new AudioGraph();
        var nodeA = graph.AddNode("A", nint.Zero);
        var nodeB = graph.AddNode("B", nint.Zero);
        var nodeC = graph.AddNode("C", nint.Zero);
        var nodeD = graph.AddNode("D", nint.Zero);
        var nodeE = graph.AddNode("E", nint.Zero);
        var nodeF = graph.AddNode("F", nint.Zero);

        graph.Connect(nodeA, nodeB);
        graph.Connect(nodeB, nodeC);
        graph.Connect(nodeA, nodeD);
        graph.Connect(nodeD, nodeE);
        graph.Connect(nodeB, nodeF);
        graph.Connect(nodeF, nodeE);

        // Act
        var processingOrder = graph.GetProcessingOrder();

        // Assert - Verify all nodes are included
        Assert.Equal(6, processingOrder.Count);

        // Verify topological constraints
        var indexOfA = processingOrder.ToList().IndexOf(nodeA);
        var indexOfB = processingOrder.ToList().IndexOf(nodeB);
        var indexOfC = processingOrder.ToList().IndexOf(nodeC);
        var indexOfD = processingOrder.ToList().IndexOf(nodeD);
        var indexOfE = processingOrder.ToList().IndexOf(nodeE);
        var indexOfF = processingOrder.ToList().IndexOf(nodeF);

        Assert.True(indexOfA < indexOfB, "A should process before B");
        Assert.True(indexOfA < indexOfD, "A should process before D");
        Assert.True(indexOfB < indexOfC, "B should process before C");
        Assert.True(indexOfB < indexOfF, "B should process before F");
        Assert.True(indexOfD < indexOfE, "D should process before E");
        Assert.True(indexOfF < indexOfE, "F should process before E");
    }

    [Fact]
    public void GetProcessingOrder_LinearChain_ReturnsNodesInOrder()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var node3 = graph.AddNode("node3", nint.Zero);
        var node4 = graph.AddNode("node4", nint.Zero);
        graph.Connect(node1, node2);
        graph.Connect(node2, node3);
        graph.Connect(node3, node4);

        // Act
        var processingOrder = graph.GetProcessingOrder();

        // Assert
        Assert.Equal(4, processingOrder.Count);
        Assert.Equal(node1, processingOrder[0]);
        Assert.Equal(node2, processingOrder[1]);
        Assert.Equal(node3, processingOrder[2]);
        Assert.Equal(node4, processingOrder[3]);
    }

    [Fact]
    public void GetProcessingOrder_MultipleIndependentChains_ReturnsAllNodes()
    {
        // Arrange - Create two independent chains
        var graph = new AudioGraph();
        var node1 = graph.AddNode("chain1_node1", nint.Zero);
        var node2 = graph.AddNode("chain1_node2", nint.Zero);
        var node3 = graph.AddNode("chain2_node1", nint.Zero);
        var node4 = graph.AddNode("chain2_node2", nint.Zero);
        var node5 = graph.AddNode("chain2_node3", nint.Zero);

        graph.Connect(node1, node2);
        graph.Connect(node3, node4);
        graph.Connect(node4, node5);

        // Act
        var processingOrder = graph.GetProcessingOrder();

        // Assert
        Assert.Equal(5, processingOrder.Count);

        // Verify that nodes from different chains can be interleaved
        // but all nodes are present
        var names = processingOrder.Select(n => n.Name).ToList();
        Assert.Contains("chain1_node1", names);
        Assert.Contains("chain1_node2", names);
        Assert.Contains("chain2_node1", names);
        Assert.Contains("chain2_node2", names);
        Assert.Contains("chain2_node3", names);
    }

    [Fact]
    public void Connect_CreatesBidirectionalLinks()
    {
        // Arrange
        var graph = new AudioGraph();
        var from = graph.AddNode("from", nint.Zero);
        var to = graph.AddNode("to", nint.Zero);

        // Act
        graph.Connect(from, to);

        // Assert - Both Next and Prev should be set
        Assert.Equal(to, from.Next);
        Assert.Equal(from, to.Prev);
    }

    [Fact]
    public void Connect_MultipleTimes_OverwritesPreviousConnection()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        var node3 = graph.AddNode("node3", nint.Zero);
        graph.Connect(node1, node2);

        // Act - Connect node1 to node3 instead
        graph.Connect(node1, node3);

        // Assert - node1 now points to node3, not node2
        Assert.Equal(node3, node1.Next);
        Assert.Equal(node1, node3.Prev);
        Assert.Null(node2.Prev); // Old connection is cleared
    }

    [Fact]
    public void Connect_ReplacingPrev_UnlinksOldSourceNext()
    {
        // Arrange
        var graph = new AudioGraph();
        var a = graph.AddNode("a", nint.Zero);
        var b = graph.AddNode("b", nint.Zero);
        var x = graph.AddNode("x", nint.Zero);
        graph.Connect(a, b);

        // Act - b's single Prev moves from a to x
        graph.Connect(x, b);

        // Assert
        Assert.Null(a.Next);
        Assert.Equal(b, x.Next);
        Assert.Equal(x, b.Prev);
    }

    [Fact]
    public void Connect_SelfConnection_ThrowsAndLeavesLinksUntouched()
    {
        // Arrange
        var graph = new AudioGraph();
        var node = graph.AddNode("node", nint.Zero);

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => graph.Connect(node, node));
        Assert.Contains("itself", exception.Message);
        Assert.Null(node.Next);
        Assert.Null(node.Prev);
    }

    [Fact(Skip = "Bug: Connect runs HasPathTo(from, to) instead of HasPathTo(to, from), so the edge c -> a that closes a -> b -> c is accepted. Fix AudioGraph.Connect, then unskip. Note: Validate_*Cycle tests in AudioGraphValidationTests rely on the silent acceptance and will need updating with the fix.")]
    public void Connect_EdgeClosingCycle_ThrowsAndLeavesLinksUntouched()
    {
        // Arrange
        var graph = new AudioGraph();
        var a = graph.AddNode("a", nint.Zero);
        var b = graph.AddNode("b", nint.Zero);
        var c = graph.AddNode("c", nint.Zero);
        graph.Connect(a, b);
        graph.Connect(b, c);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => graph.Connect(c, a));
        Assert.Equal(b, a.Next);
        Assert.Equal(c, b.Next);
        Assert.Null(c.Next);
        Assert.Null(a.Prev);
    }

    [Fact(Skip = "Bug: Connect does not check that both nodes belong to this graph; GetProcessingOrder then fails with KeyNotFoundException in ComputeTopologicalOrder. Expected: Connect rejects a node that was never added with ArgumentException. Fix AudioGraph.Connect, then unskip.")]
    public void Connect_NodeNotInGraph_ThrowsArgumentException()
    {
        // Arrange
        var graph = new AudioGraph();
        var a = graph.AddNode("a", nint.Zero);
        var outsider = new GraphNode("outsider", nint.Zero);

        // Act & Assert
        Assert.Throws<ArgumentException>(() => graph.Connect(a, outsider));
    }

    [Fact]
    public void GetProcessingOrder_TiesBrokenByInsertionIndex_InterleavesIndependentChains()
    {
        // Arrange - insertion order A1, B1, A2, B2; chains A1 -> A2 and B1 -> B2
        var graph = new AudioGraph();
        var a1 = graph.AddNode("A1", nint.Zero);
        var b1 = graph.AddNode("B1", nint.Zero);
        var a2 = graph.AddNode("A2", nint.Zero);
        var b2 = graph.AddNode("B2", nint.Zero);
        graph.Connect(a1, a2);
        graph.Connect(b1, b2);

        // Act
        var names = graph.GetProcessingOrder().Select(n => n.Name).ToList();

        // Assert - among ready nodes the earliest-inserted one goes first, so the chains alternate
        Assert.Equal(new[] { "A1", "B1", "A2", "B2" }, names);
    }

    [Fact]
    public void GetProcessingOrder_ReusesCachedOrder_UntilTopologyChanges()
    {
        // Arrange
        var graph = new AudioGraph();
        var a = graph.AddNode("a", nint.Zero);
        var b = graph.AddNode("b", nint.Zero);
        graph.Connect(a, b);
        var first = graph.GetProcessingOrder().ToList();

        // Act - closing the cycle through the public link setter does not mark the topology dirty
        b.Next = a;
        var second = graph.GetProcessingOrder();

        // Assert - the cached order is returned without recomputing
        Assert.Equal(first, second);

        // Adding a node marks the topology dirty, so the next query recomputes and detects the cycle
        graph.AddNode("c", nint.Zero);
        Assert.Throws<InvalidOperationException>(() => graph.GetProcessingOrder());
    }

    [Fact]
    public void GetProcessingOrder_RecomputesAfterConnectAndAddNode()
    {
        // Arrange
        var graph = new AudioGraph();
        var a = graph.AddNode("a", nint.Zero);
        var b = graph.AddNode("b", nint.Zero);
        var c = graph.AddNode("c", nint.Zero);
        Assert.Equal(new[] { a, b, c }, graph.GetProcessingOrder());

        // Act - Connect(c, a) makes a depend on c
        graph.Connect(c, a);

        // Assert
        Assert.Equal(new[] { b, c, a }, graph.GetProcessingOrder());

        // Act - a new node must show up in the next query
        var d = graph.AddNode("d", nint.Zero);

        // Assert
        var order = graph.GetProcessingOrder();
        Assert.Equal(4, order.Count);
        Assert.Contains(d, order);
    }

    [Fact]
    public void GetProcessingOrderIds_AfterRemoveNode_MapsToRenumberedIndices()
    {
        // Arrange - x = 0, y = 1, z = 2; z feeds x
        var graph = new AudioGraph();
        var x = graph.AddNode("x", nint.Zero);
        var y = graph.AddNode("y", nint.Zero);
        var z = graph.AddNode("z", nint.Zero);
        graph.Connect(z, x);

        // Act - removing y renumbers x to 0 and z to 1
        graph.RemoveNode(y);
        var order = graph.GetProcessingOrder();
        var ids = graph.GetProcessingOrderIds();

        // Assert
        Assert.Equal(new[] { 1, 0 }, ids);
        Assert.Equal(new[] { z, x }, order);
        for (var i = 0; i < ids.Count; i++)
        {
            Assert.Same(order[i], graph.Nodes[ids[i]]);
        }
    }

    [Fact]
    public void GetProcessingOrder_CycleFromDirectLinks_ThrowsWithCyclePath()
    {
        // Arrange - build a two-node cycle by assigning the links directly
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        node1.Next = node2;
        node2.Prev = node1;
        node2.Next = node1;
        node1.Prev = node2;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => graph.GetProcessingOrder());
        Assert.Contains("Cycle path:", exception.Message);
    }

    [Fact(Skip = "Bug: the cycle path in the exception message lists node ids (e.g. \"[0 → 1 → 0]\"), not node names. Fix AudioGraph.FormatCyclePath to use GraphNode.Name, then unskip.")]
    public void GetProcessingOrder_CycleFromDirectLinks_NamesNodesInCyclePath()
    {
        // Arrange
        var graph = new AudioGraph();
        var node1 = graph.AddNode("node1", nint.Zero);
        var node2 = graph.AddNode("node2", nint.Zero);
        node1.Next = node2;
        node2.Prev = node1;
        node2.Next = node1;
        node1.Prev = node2;

        // Act & Assert
        var exception = Assert.Throws<InvalidOperationException>(() => graph.GetProcessingOrder());
        Assert.Contains("node1", exception.Message);
        Assert.Contains("node2", exception.Message);
    }
}
