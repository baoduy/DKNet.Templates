@Product
Feature: Input-safety guard on the guarded sample requests
  DRK-2718 §5 "Input-safety guard in the template samples, and packages on the newest .NET 10 versions" —
  every guarded sample request refuses script markup and SQL statement text, a guard failure next to a taken
  product name keeps the 409, and the sample requests that are not guarded behave as before.

  @integration
  Scenario Outline: Every guarded sample request refuses script markup and SQL statement text
    Given catalogue-ops is signed in with every product scope
    And the product "Widget" priced 9.99 SGD exists
    When catalogue-ops sends <request> with <field> set to <value>
    Then the response is 400 with code <code> for <field>

    Examples:
      | request                         | field                 | value                            | code                  |
      | a purchase order create         | the customer name     | "SELECT Name FROM dto.Accounts"  | "input.sql-pattern"   |
      | a purchase order list           | the customer filter   | "<script>alert(1)</script>"      | "input.script-markup" |
      | a purchase order list           | the customer filter   | "DROP TABLE Customers"           | "input.sql-pattern"   |
      | a product create                | the product name      | "<script>alert(1)</script>"      | "input.script-markup" |
      | a product create                | the product name      | "SELECT Name FROM dto.Accounts"  | "input.sql-pattern"   |
      | a "Widget" approval             | the approver name     | "<script>alert(1)</script>"      | "input.script-markup" |
      | a "Widget" approval             | the approver name     | "DROP TABLE Customers"           | "input.sql-pattern"   |
      | a "Widget" supplier reference   | the supplier reference| "<script>alert(1)</script>"      | "input.script-markup" |
      | a "Widget" supplier reference   | the supplier reference| "DROP TABLE Customers"           | "input.sql-pattern"   |
      | a "Widget" discontinue          | the replacement name  | "<script>alert(1)</script>"      | "input.script-markup" |
      | a "Widget" discontinue          | the replacement name  | "SELECT Name FROM dto.Accounts"  | "input.sql-pattern"   |

  @integration
  Scenario: A guard failure next to a taken product name keeps the 409
    Given catalogue-ops holds the scope "products.write"
    And a product named "<script>alert(1)</script>" was stored before this change
    When catalogue-ops creates the product "<script>alert(1)</script>" priced 12.00 SGD
    Then the response is 409 with code "precondition.product-name-taken"
    And the response also lists "input.script-markup" for the product name

  @integration
  Scenario Outline: Sample requests that are not guarded behave as before
    Given treasury-ops and catalogue-ops are signed in with every scope
    When <actor> <action>
    Then the response is <status>

    Examples:
      | actor          | action                                                          | status |
      | treasury-ops   | changes the amount of an open purchase order to 250.00 SGD      | 200    |
      | treasury-ops   | cancels an open purchase order                                  | 200    |
      | treasury-ops   | deletes a purchase order                                        | 200    |
      | treasury-ops   | gets a purchase order by its id                                 | 200    |
      | catalogue-ops  | changes the price of "Widget" to 12.00 SGD                      | 200    |
      | catalogue-ops  | lists products                                                  | 200    |
      | catalogue-ops  | gets "Widget" by its id                                         | 200    |
      | catalogue-ops  | deletes the discontinued product "Gizmo"                        | 204    |
      | catalogue-ops  | asks for the product summary                                    | 200    |

  @integration
  Scenario: A taken product name still answers 409
    Given catalogue-ops holds the scope "products.write"
    And the product "Widget" priced 9.99 SGD exists
    When catalogue-ops creates the product "Widget" priced 12.00 SGD
    Then the response is 409 with code "precondition.product-name-taken"
