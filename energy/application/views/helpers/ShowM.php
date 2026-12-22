<?php

class Zend_View_Helper_ShowM extends Zend_View_Helper_Abstract
{
    public function showM($num)
    {
        if ($num==="-") { return "-";}
        return number_format($num/1000,4);
    }
}