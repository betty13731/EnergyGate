<?php

class Zend_View_Helper_ShowKB extends Zend_View_Helper_Abstract
{
    public function showKB($num)
    {
        if ($num==="-") { return "-";}
        return number_format($num/1000,3);
    }
}