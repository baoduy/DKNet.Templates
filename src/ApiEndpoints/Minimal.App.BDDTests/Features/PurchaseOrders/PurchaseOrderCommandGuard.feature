@PurchaseOrder
Feature: Every command in the template is guarded by one rule
  DRK-2765 §5 "Every command in the template is guarded by one rule" — the @integration scenarios. The @unit
  scenarios are Minimal.App.Tests/Architecture/CommandGuardTests.cs (pins: ScaffoldTests). "Every request refused
  today is still refused with the same code" already runs as ProductInputSafety.feature and
  PurchaseOrderInputSafety.feature rows, so it is not repeated here.

  @integration
  Scenario Outline: Unsafe text in the login name never causes a guard refusal
    Given treasury-ops is signed in with the login name "<login name>"
    And treasury-ops has an open purchase order for "Acme Pte Ltd" of 100.00 SGD
    When treasury-ops <action>
    Then the request succeeds

    Examples:
      | login name                  | action                                                        |
      | <script>alert(1)</script>   | creates a purchase order for "Acme Pte Ltd" of 50.00 SGD      |
      | <script>alert(1)</script>   | cancels the purchase order                                    |
      | <script>alert(1)</script>   | changes the purchase order amount to 150.00 SGD               |
      | <script>alert(1)</script>   | deletes the purchase order                                    |
      | DROP TABLE Customers        | cancels the purchase order                                    |

  @integration
  Scenario: A command's own rules still run after the guard
    Given treasury-ops is signed in
    And treasury-ops has an open purchase order for "Acme Pte Ltd" of 100.00 SGD
    When treasury-ops changes the purchase order amount to 0.00 SGD
    Then the response is 400 for the amount
