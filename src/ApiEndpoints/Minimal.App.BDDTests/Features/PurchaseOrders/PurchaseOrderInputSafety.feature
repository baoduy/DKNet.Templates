@PurchaseOrder
Feature: Input-safety guard on the purchase-order sample
  DRK-2718 §5 "Input-safety guard in the template samples, and packages on the newest .NET 10 versions" —
  the purchase-order scenarios. The purchase-order create request refuses script markup, SQL statement text
  and unsafe characters in the customer name, never repeats the refused value, and skips the acting user the
  server fills from the login.

  @integration
  Scenario: A purchase order with script markup in the customer name is refused
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer "<script>alert(1)</script>" with amount 100.00 SGD
    Then the response is 400 with code "input.script-markup" for the customer name

  @integration
  Scenario: A purchase order with an ordinary customer name is created
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer "O'Brien" with amount 100.00 SGD
    Then the purchase order is created

  @integration
  Scenario: A guard refusal never repeats the refused value
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer "<script>alert(1)</script>" with amount 100.00 SGD
    Then no error message in the response contains "<script>alert(1)</script>"

  @integration
  Scenario: The guard accepts the SQL-check cost the requester agreed to
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer "Please select one from the list" with amount 100.00 SGD
    Then the response is 400 with code "input.sql-pattern" for the customer name

  @integration
  Scenario: The acting user filled from the login is not checked by the guard
    Given treasury-ops is signed in with the login name "<script>alert(1)</script>"
    When treasury-ops creates a purchase order for customer "Acme Pte Ltd" with amount 100.00 SGD
    Then the purchase order is created

  @integration
  Scenario Outline: The purchase-order customer name refuses unsafe characters
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer <name> with amount 100.00 SGD
    Then the result is <result>

    Examples:
      | name                                   | result                                                       |
      | "Hoàng Văn Đức"                        | the purchase order is created                                |
      | "admin" followed by a zero-width space | 400 with code "input.unsafe-characters" for the customer name |
      | "abc" followed by a bell character     | 400 with code "input.unsafe-characters" for the customer name |
      | "abc" starting with a byte-order mark  | 400 with code "input.unsafe-characters" for the customer name |
      | "abc" with a right-to-left override    | 400 with code "input.unsafe-characters" for the customer name |
      | "abc" followed by the null character   | 400 with code "input.unsafe-characters" for the customer name |

  @integration
  Scenario: An existing validation failure keeps today's response
    Given treasury-ops is signed in
    When treasury-ops creates a purchase order for customer "Acme Pte Ltd" with amount 0
    Then the response is 400 with code "GreaterThanValidator" for the amount
